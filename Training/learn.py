"""Small on-policy actor/critic. Simulation and sampling stay in C#."""
import copy
import gzip
import hashlib
import io
import json
import shutil
import time

import numpy as np
import torch
from torch import nn

from series import ROOT, digest, save

TOLERANCE = 2e-5


class Policy(nn.Module):
    def __init__(self, features, deep=False):
        super().__init__()
        self.hidden = nn.Linear(len(features), 64 if deep else 16)
        self.middle = nn.Linear(64, 32) if deep else None
        self.heads = nn.Linear(32 if deep else 16, 2)
        # A weak prior keeps the first generation moving. Both layers,
        # including these initial weights, are trained by the same optimiser.
        with torch.no_grad():
            for i, (name, weight) in enumerate([("reference", .7), ("wait", -1.5), ("keep", .8)]):
                self.hidden.weight[i].zero_()
                self.hidden.weight[i, features.index(name)] = 1
                if self.middle is not None:
                    self.middle.weight[i].zero_()
                    self.middle.weight[i, i] = 1
                self.heads.weight[0, i] = weight

    def forward(self, x):
        h = self.hidden(x).tanh()
        if self.middle is not None:
            h = self.middle(h).tanh()
        y = self.heads(h)
        return y[..., 0], y[..., 1].tanh()


def weights(model, schema):
    result = dict(Version=schema["Version"], Features=schema["Features"],
                  Hidden=model.hidden.weight.tolist(), Bias=model.hidden.bias.tolist(),
                  Heads=model.heads.weight.tolist(), Offset=model.heads.bias.tolist())
    if model.middle is not None:
        result.update(Middle=model.middle.weight.tolist(), MiddleBias=model.middle.bias.tolist())
    result["ID"] = hashlib.sha256(json.dumps(result, sort_keys=True, allow_nan=False).encode()).hexdigest()
    return result


def training_games(games):
    for game in games:
        result = game["Result"]
        job = result["Job"]
        if job["Set"] != "Training" or result["Status"] != "done" or not job["Explore"]:
            raise ValueError("Keine zulässige Trainingspartie.")
        if job["Lesson"] and (not result["Alternatives"] or not result["ModelDecisions"]):
            continue
        yield game, result, job


def examples(stage, games, features, switch_cost):
    for game, result, job in training_games(games):
        actors = 1 + (job["Rival"] == "current")
        with gzip.open(stage / game["File"], "rb") as f:
            for line in f:
                row = json.loads(line)
                if "Result" in row:
                    if row["Result"] != result:
                        raise ValueError("Abweichende Ergebniszeile.")
                    break
                if row["Actor"] != "current":
                    continue
                choice = row["Choice"]
                own = choice["Side"] == job["Side"]
                count = result["ModelDecisions" if own else "RivalDecisions"]
                target = result["Reward"] * (1 if own else -1)
                options = choice["Options"]
                x = [o["Input"] for o in options]
                selected = row["Selected"]
                same = features.index("same_zone")
                if options[selected]["Zone"] >= 0 and not x[selected][same] and any(v[same] for v in x):
                    target -= switch_cost
                # One game has unit mass even when both sides use the current
                # policy, or it has many more participants than another game.
                yield x, selected, target, 1/(actors*count), row["Probabilities"], row["Value"]
            else:
                raise ValueError("Abschlusszeile fehlt.")


def batches(samples, limit):
    batch = []
    for sample in samples:
        batch.append(sample)
        if len(batch) == limit:
            yield batch
            batch = []
    if batch:
        yield batch


def tensors(batch, width, device):
    n = max(len(row[0]) for row in batch)
    zero = [0.] * width
    inputs, actions, rewards, scales, expected, values = zip(*batch)
    x = torch.tensor([v + [zero]*(n-len(v)) for v in inputs], dtype=torch.float32)
    mask = torch.arange(n)[None, :] < torch.tensor([len(v) for v in inputs])[:, None]
    prob = torch.tensor([v + [0.]*(n-len(v)) for v in expected])
    return tuple(t.to(device) for t in (x, mask, torch.tensor(actions), torch.tensor(rewards, dtype=torch.float32),
                                       torch.tensor(scales), prob, torch.tensor(values, dtype=torch.float32)))


def binary_batches(stage, games, features, switch_cost, limit, device):
    """Read RDB1 directly into one batch, crossing file boundaries in schedule order."""
    capacity = 5
    dtype = np.dtype([("own", "<i4"), ("count", "<i4"), ("selected", "<i4"), ("value", "<f4"),
                      ("prob", "<f4", capacity), ("x", "<f4", (capacity, len(features)))])
    rows = np.empty(limit, dtype=dtype)
    rewards = np.empty(limit, dtype=np.float64)
    scales = np.empty(limit, dtype=np.float32)
    same, wait = features.index("same_zone"), features.index("wait")

    def pack(size):
        data = rows[:size]
        n = data["count"].max()
        selected = data["selected"].astype(np.int64)
        mask = np.arange(n) < data["count"][:, None]
        x = data["x"][:, :n]
        chosen = x[np.arange(size), selected]
        changed = (chosen[:, wait] == 0) & (chosen[:, same] == 0) & (x[:, :, same] != 0).any(1)
        target = (rewards[:size] - switch_cost * changed).astype(np.float32)
        # The first batch remains live for the post-update probe.
        return tuple(torch.from_numpy(a.copy()).to(device) for a in
                     (x, mask, selected, target, scales[:size], data["prob"][:, :n], data["value"]))

    used = 0
    for game, result, job in training_games(games):
        both = job["Rival"] == "current"
        own = result["ModelDecisions"]
        rival = result["RivalDecisions"] if both else 0
        remaining = own + rival
        with (stage / game["File"]).open("rb") as f:
            if f.read(4) != b"RDB1":
                raise ValueError("Unbekanntes Binärformat.")
            seen = 0
            while remaining:
                count = min(limit-used, remaining)
                part = rows[used:used+count]
                if f.readinto(part) != part.nbytes:
                    raise ValueError("Unvollständige Trainingsdaten.")
                if (not np.isin(part["own"], (0, 1)).all() or (part["count"] > capacity).any()
                        or (part["selected"] < 0).any() or (part["selected"] >= part["count"]).any()):
                    raise ValueError("Ungültige Entscheidung in Binärdaten.")
                seen += int(part["own"].sum())
                counts = np.where(part["own"], own, rival)
                if not counts.all():
                    raise ValueError("Unerwartete Modellseite.")
                rewards[used:used+count] = np.where(part["own"], result["Reward"], -result["Reward"])
                if "Adjustment" in game:
                    if both:
                        raise ValueError("Rollenbezogene Rückmeldung nur für die untersuchte Seite.")
                    rewards[used:used+count] += game["Adjustment"]
                scales[used:used+count] = game.get("Weight", 1.) / ((1 + both) * counts)
                remaining -= count
                used += count
                if used == limit:
                    yield pack(used)
                    used = 0
            if seen != own or json.loads(f.read())["Result"] != result:
                raise ValueError("Abweichende Ergebniszeile.")
    if used:
        yield pack(used)


def scores(model, x, mask):
    logits, estimates = model(x)
    return logits.masked_fill(~mask, -1e9), (estimates * mask).sum(1) / mask.sum(1)


class Trainer:
    def __init__(self, args, previous, schema):
        self.args = args
        self.schema = schema
        self.features = schema["Features"]
        self.prior = None
        self.fallback = None
        torch.set_num_threads(1)
        torch.manual_seed(args.random_seed)
        self.deep = getattr(args, "deep", False)
        self.model = Policy(self.features, self.deep)
        if previous:
            record = json.loads((previous / "result.json").read_text())
            if digest(previous / "state.pt") != record["Training"]["StateSHA256"]:
                raise ValueError("Prüfsumme des Zwischenstands stimmt nicht.")
            state = torch.load(previous / "state.pt", map_location="cpu", weights_only=True)
            if state["config"] != digest(previous.parent / "config.json") or state["cursor"] != record["Cursor"]:
                raise ValueError("Zwischenstand gehört nicht zu diesem Lauf.")
            self.model.load_state_dict(state["model"])
            torch.set_rng_state(state["rng"])
            self.prior = state["prior"]
            if weights(self.model, schema)["ID"] != state["id"]:
                raise ValueError("Prüfsumme der Gewichte stimmt nicht.")
        device = args.device
        if device == "mps":
            try:
                if not torch.backends.mps.is_available():
                    raise RuntimeError("Metal nicht verfügbar")
                torch.ones(8, device="mps").sum().item()
            except RuntimeError as err:
                self.fallback = str(err)
                device = "cpu"
        self.device = device
        self.model.to(device)
        self.optimizer = torch.optim.Adam(self.model.parameters(), lr=args.lr, foreach=False)
        if previous:
            self.optimizer.load_state_dict(state["optimizer"])
            for group in self.optimizer.param_groups:
                group["lr"] = args.lr
        print(f"PyTorch {torch.__version__} · Gerät {next(self.model.parameters()).device}" +
              (f" · Rückfall auf CPU ({self.fallback})" if self.fallback else ""), flush=True)

    def networks(self):
        nets = {"current": weights(self.model, self.schema)}
        if self.prior:
            nets["previous"] = self.prior
        return nets

    def update(self, stage, data, generation):
        before = self.networks()["current"]
        # No optimiser step until all on-policy examples have contributed.
        # The model stays fixed while streaming the block in small batches.
        if self.device == "mps":
            # Preserve the last complete optimiser state even if the device
            # fails in the middle of an update. Replay this same block on CPU.
            backup = io.BytesIO()
            torch.save((self.model.state_dict(), self.optimizer.state_dict()), backup)
        try:
            report = self._gradient(stage, data["Games"])
        except RuntimeError as err:
            if self.device != "mps":
                raise
            self.device = "cpu"
            self.fallback = str(err)
            print(f"Metal-Fehler, wiederhole Lernschritt auf CPU ({err})", flush=True)
            backup.seek(0)
            model, optimizer = torch.load(backup, map_location="cpu", weights_only=True)
            self.model = Policy(self.features, self.deep)
            self.model.load_state_dict(model)
            self.optimizer = torch.optim.Adam(self.model.parameters(), lr=self.args.lr, foreach=False)
            self.optimizer.load_state_dict(optimizer)
            report = self._gradient(stage, data["Games"])
        self.prior = before
        after = weights(self.model, self.schema)
        if after["ID"] == before["ID"]:
            raise ValueError("Keine Änderung der Gewichte.")
        started = time.monotonic()
        save(stage / "weights.json", after)
        torch.save(dict(model=self.model.state_dict(), optimizer=self.optimizer.state_dict(),
                        prior=before, id=after["ID"], generation=generation, rng=torch.get_rng_state(),
                        random_seed=self.args.random_seed, cursor=data["Cursor"],
                        config=digest(self.args.output / "config.json")), stage / "state.pt")
        report.update(Generation=generation, Before=before["ID"], After=after["ID"],
                      StateSHA256=digest(stage / "state.pt"), SaveSeconds=time.monotonic()-started,
                      Torch=str(torch.__version__), Device=str(next(self.model.parameters()).device),
                      Requested=self.args.device, Fallback=self.fallback)
        print(f"Generation {generation} · {report['Examples']} Entscheidungen · "
              f"{report['Changed']} andere Zielwahlen bei {report['Probes']} gleichen Beobachtungen · "
              f"{report['Before'][:10]} → {report['After'][:10]}", flush=True)
        return report

    def _gradient(self, stage, games):
        self.optimizer.zero_grad(set_to_none=True)
        loss_sum = read = compute = error = 0.
        count = maximum = allocated = 0
        probes = None
        if self.args.transport == "binary":
            stream = binary_batches(stage, games, self.features, self.args.switch_cost, self.args.batch, self.device)
        else:
            samples = examples(stage, games, self.features, self.args.switch_cost)
            stream = (tensors(batch, len(self.features), self.device) for batch in batches(samples, self.args.batch))
        start = time.monotonic()
        for x, mask, actions, rewards, scales, expected, values in stream:
            read += time.monotonic() - start
            start = time.monotonic()
            logits, estimates = scores(self.model, x, mask)
            log_prob = logits.log_softmax(1)
            error = max(error, (log_prob.exp()-expected).abs().max().item(), (estimates-values).abs().max().item())
            if not error <= TOLERANCE:
                raise ValueError(f"Abweichung zwischen C# und PyTorch ({error})")
            if probes is None:
                probes = (x, mask, logits.detach().argmax(1))
            selected = log_prob.gather(1, actions[:, None]).squeeze(1)
            advantage = rewards-estimates
            loss = ((-selected*advantage.detach() + .5*advantage.square())*scales).sum()/len(games)
            loss.backward()
            loss_sum += loss.item()
            count += len(actions)
            maximum = max(maximum, len(actions))
            if self.device == "mps":
                torch.mps.synchronize()
                allocated = max(allocated, torch.mps.driver_allocated_memory())
            compute += time.monotonic()-start
            start = time.monotonic()
        read += time.monotonic() - start
        start = time.monotonic()
        if not count:
            raise ValueError("Keine Modellentscheidung im Trainingsblock.")
        nn.utils.clip_grad_norm_(self.model.parameters(), 1., error_if_nonfinite=True)
        self.optimizer.step()
        with torch.no_grad():
            x, mask, old = probes
            changed = (scores(self.model, x, mask)[0].argmax(1) != old).sum().item()
        compute += time.monotonic()-start
        return dict(Examples=count, Batch=maximum, Loss=loss_sum, Changed=changed, Probes=len(old),
                    MaxError=error, ReadSeconds=read, LearnSeconds=compute, MetalBytes=allocated)

    def export(self, out, previous):
        import onnx
        import onnxruntime as ort

        model = copy.deepcopy(self.model).cpu().eval()
        path = out / "candidate.onnx"
        fixed = torch.linspace(-1., 1., 32*len(self.features)).reshape(32, -1)
        with torch.no_grad():
            expected = model(fixed)
            torch.onnx.export(model, fixed, path, input_names=["options"], output_names=["logit", "value"],
                              dynamic_axes={k: {0: "alternatives"} for k in ("options", "logit", "value")},
                              opset_version=17, dynamo=False)
        graph = onnx.load(path)
        onnx.helper.set_model_props(graph, {"redoubt.schema": str(self.schema["Version"]),
                                            "redoubt.features": ",".join(self.features)})
        onnx.checker.check_model(graph)
        onnx.save(graph, path)
        session = ort.InferenceSession(str(path), providers=["CPUExecutionProvider"])
        actual = session.run(None, {"options": fixed.numpy()})
        errors = [float((t-torch.from_numpy(v)).abs().max()) for t, v in zip(expected, actual)]
        if len(actual) != 2 or not all(err <= TOLERANCE for err in errors):
            raise ValueError(f"ONNX-Vergleich fehlgeschlagen ({errors})")
        save(out / "candidate.json", dict(SHA256=digest(path), Schema=self.schema["Version"],
             Features=self.features, Inputs=f"options float32 [N,{len(self.features)}]", Outputs=["logit", "value"],
             Model=weights(model, self.schema)["ID"], Checkpoint=previous.name, License="MIT",
             Origin="Redoubt, lokale Simulation, keine fremden Gewichte oder Spieldaten",
             Configuration=json.loads((out / "config.json").read_text()), Tolerance=TOLERANCE,
             MaxErrors=errors, Release=False))
        shutil.copyfile(ROOT / "LICENSE", out / "LICENSE")
        print(f"ONNX · maximale Abweichungen {errors} · SHA-256 {digest(path)}")
