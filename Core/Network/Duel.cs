using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Redoubt;

// Only the game thread touches Battle. At most one sealed turn can be in
// flight. New input waits in a separate, bounded list for the following turn.
public sealed class Duel
{
    private readonly List<PlayerCommand> pending=[];
    private readonly Session[] actors;
    private readonly Battle battle;
    private PlayerCommand[]? sent;
    private ulong checksum;
    private Task<byte[]>? exchange;
    public Session Session { get; }
    public string? Feedback { get; private set; }

    internal Duel(DuelSettings settings,Side player,int seed)
    {
        battle=Battle.TwoPlayers(settings,seed);
        Session=new(()=>battle,player,Difficulty.Normal) { Network=this };
        // Isolate both command selections from the local UI and saved groups.
        actors=[new(()=>battle,Side.Blue,Difficulty.Normal),new(()=>battle,Side.Gold,Difficulty.Normal)];
    }

    internal string? Queue(PlayerCommand input)
    {
        if (battle.Finished || battle.Paused) return "Partie angehalten";
        if (!input.Valid(battle.Map) || !battle.Owns(Session.Player,input.Ids))
            return "Ungültiger Auftrag oder Auswahl zu groß";
        if (pending.Count>=DuelFrame.MaxCommands || pending.Sum(c=>c.Ids.Length)+input.Ids.Length>DuelFrame.MaxUnits)
            return "Zu viele Befehle in diesem Schritt";
        pending.Add(input with { Units=[..input.Ids] });
        return null;
    }

    internal byte[] Seal()
    {
        if (sent!=null || battle.Finished) throw new InvalidOperationException();
        // Units selected during the preceding exchange may since have fallen.
        sent=[..pending.Where(c=>battle.Owns(Session.Player,c.Ids))];
        pending.Clear();
        checksum=battle.Tick%DuelFrame.Interval==0 ? battle.Checksum() : 0;
        return DuelFrame.Encode(battle.Tick,checksum,sent);
    }

    internal void Complete(byte[] payload)
    {
        if (sent==null) throw new InvalidOperationException();
        var remote=DuelFrame.Decode(payload,battle.Tick,checksum,battle.Map);
        var other=Session.Player.Other();
        // Validate the entire packet before executing even the first command.
        if (remote.Any(c=>!battle.Owns(other,c.Ids))) throw new InvalidDataException();
        // A queue position is meaningful only in the immutable line the player
        // saw. Earlier commands or a graduation during I/O can shift the slots.
        var lines=new Dictionary<int,TrainingLine?>();
        foreach (var command in sent.Concat(remote).Concat(pending))
            if (command.EditedQueue is int id) lines[id]=battle.TrainingAt(id);
        bool Stale(PlayerCommand command) => command.EditedQueue is int id &&
            !ReferenceEquals(lines[id],battle.TrainingAt(id));
        const string changed="Ausbildungsauftrag geändert. Bitte erneut auswählen.";
        Feedback=null;
        foreach (var actor in actors)
        {
            bool local=actor.Player==Session.Player;
            foreach (var input in local ? sent : remote)
            {
                actor.Selection.Clear();
                actor.Selection.UnionWith(input.Ids);
                string? result=Stale(input) ? changed : battle.CheckCapacity(actor.Player,input) ?? input.Execute(actor);
                if (local && result!=null) Feedback=result;
            }
        }
        sent=null;
        Session.AdvanceTurn();
        if (pending.RemoveAll(Stale)>0) Feedback=changed;
    }

    // Poll from the main thread, never wait on it for network I/O.
    public bool TryStep(DuelLink link)
    {
        exchange??=link.ExchangeAsync(Seal());
        if (!exchange.IsCompleted) return false;
        var payload=exchange.GetAwaiter().GetResult();
        exchange=null;
        Complete(payload);
        return true;
    }

    public async Task ConfirmResultAsync(DuelLink link)
    {
        if (!battle.Finished) throw new InvalidOperationException();
        byte[] end=new byte[14];
        BinaryPrimitives.WriteUInt16LittleEndian(end,12);
        BinaryPrimitives.WriteInt32LittleEndian(end.AsSpan(2),~battle.Tick);
        BinaryPrimitives.WriteUInt64LittleEndian(end.AsSpan(6),battle.Checksum());
        var other=await link.ExchangeAsync(end).ConfigureAwait(false);
        if (!other.AsSpan().SequenceEqual(end.AsSpan(2))) throw new InvalidDataException();
    }
}

public sealed partial class Battle
{
    internal bool Owns(Side side,int[] ids) => ids.All(id=>pieces.TryGetValue(id,out var p) && p.Side==side);
    internal TrainingLine? TrainingAt(int id) => training.GetValueOrDefault(id);

    // Include reservations, especially the follow-up orders placed when
    // a planned officer graduates. A stalled queue must stay bounded too.
    internal string? CheckCapacity(Side side,PlayerCommand input)
    {
        if (input.Action==PlayerAction.Line || input.Action==PlayerAction.Build && (Kind)input.Value!=Kind.Biplane)
        {
            int length=input.Action==PlayerAction.Line ? input.Point!.Value.Distance(input.End!.Value)+1 : 1;
            int sites=pieces.Values.Count(p=>p.Side==side && !p.Kind.Mobile())+
                lines[(int)side].Sum(l=>l.Cells.Length-l.Next);
            return sites+length>DuelFrame.MaxUnits ? "Baulimit im Netzwerkspiel erreicht" : null;
        }
        int added=input.Action switch
        {
            PlayerAction.Build => 1,
            PlayerAction.Train or PlayerAction.Recruit => input.Option,
            PlayerAction.Plan => (input.Value==0 ? 1 : 0)+input.Plan!.Roster.Length,
            PlayerAction.Reinforce => input.Option==1 ? 1 : Platoon.Limit,
            PlayerAction.Fill => input.Plan!.Roster.Length,
            _ => 0
        };
        if (added==0) return null;
        int reserved=pieces.Values.Count(p=>p.Side==side && p.Kind.Mobile())+
            training.Where(pair=>pieces[pair.Key].Side==side).Sum(pair=>pair.Value.Batches.Sum(
                batch=>batch.Count+(batch.Plan?.Roster.Length ?? 0)));
        if (input.Action==PlayerAction.Plan && input.Value!=0 &&
            training.TryGetValue(input.Ids[0],out var line) && input.Value<=line.Batches.Length)
            reserved-=line.Batches[input.Value-1].Plan?.Roster.Length ?? 0;
        return reserved+added>DuelFrame.MaxUnits ? "Einheitenlimit im Netzwerkspiel erreicht" : null;
    }

    // Diagnostic only. Do not rely on a peer reporting an honest digest.
    // Hash integer simulation data in explicit order, never runtime hash
    // codes, localized strings, rendering positions or native float bytes.
    internal ulong Checksum()
    {
        using var buffer=new MemoryStream();
        using var w=new BinaryWriter(buffer);
        void CellValue(Cell? cell) { w.Write(cell?.X ?? -1); w.Write(cell?.Y ?? -1); }
        w.Write(Seed); w.Write(Tick); w.Write(nextId); w.Write(Finished); w.Write((int?)winner ?? -1);
        w.Write(Map.Board.Width); w.Write(Map.Board.Height);
        w.Write(front?.Round ?? 0); w.Write(front?.Elapsed ?? 0);
        for (int i=0;i<control.Length;i++)
        {
            w.Write((int?)control[i] ?? -1); w.Write((int?)captures[i].Claimant ?? -1);
            w.Write(captures[i].Ticks); w.Write(captures[i].Contested);
        }
        foreach (var side in new[]{Side.Blue,Side.Gold})
        {
            int i=(int)side;
            w.Write(supply[i]); w.Write(ammunition[i]); w.Write((int)defaults[i]); w.Write((int)succession[i]);
            foreach (int score in points[i]) w.Write(score);
            w.Write(front?.Held(side) ?? 0); w.Write(front?.Wins(side) ?? 0);
            foreach (var group in platoons[i].Values.OrderBy(g=>g.Number))
            {
                w.Write(group.Number); w.Write(group.Leader ?? -1); w.Write(group.Replacement ?? -1);
                w.Write((int)group.Tactic); w.Write((int?)group.Order?.Task ?? -1); CellValue(group.Order?.Goal);
                foreach (var kind in group.Strength) w.Write((byte)kind);
            }
            foreach (var line in lines[i])
            {
                w.Write((int)line.Kind); w.Write(line.Next);
                foreach (var cell in line.Cells) CellValue(cell);
            }
        }
        foreach (var p in pieces.Values.OrderBy(p=>p.Id))
        {
            w.Write(p.Id); w.Write((int)p.Side); w.Write((int)p.Kind); CellValue(p.Cell);
            w.Write(p.Health); w.Write(p.ReadyAt); CellValue(p.Target); w.Write(p.MoveAt); w.Write(p.FireAt);
            w.Write(p.LastAttack); w.Write(p.PlatoonNumber ?? -1); w.Write((int?)p.Assignment?.Kind ?? -1);
            w.Write(p.Assignment?.ReferenceId ?? -1); w.Write(p.Halted); w.Write((int)p.Preference);
            w.Write((int?)p.Override ?? -1); w.Write(p.ManualBayonet); w.Write(p.Garrisoned);
            w.Write((int?)p.Flight?.Phase ?? -1); w.Write((int?)p.Rally ?? -1);
        }
        foreach (var (id,line) in training.OrderBy(pair=>pair.Key))
        {
            w.Write(id); w.Write(line.ReadyAt ?? -1);
            foreach (var batch in line.Batches)
            {
                w.Write((int)batch.Kind); w.Write(batch.Count); w.Write(batch.PlatoonNumber ?? -1);
                w.Write(batch.Plan?.TakeFree ?? false);
                if (batch.Plan!=null) foreach (var kind in batch.Plan.Roster) w.Write((byte)kind);
            }
        }
        foreach (var (cell,hp) in houses.OrderBy(pair=>pair.Key.Y).ThenBy(pair=>pair.Key.X))
        { CellValue(cell); w.Write(hp); }
        foreach (var cell in breaches.OrderBy(c=>c.Y).ThenBy(c=>c.X)) CellValue(cell);
        foreach (var shot in incoming) { CellValue(shot.From); CellValue(shot.Impact.At); w.Write(shot.Impact.Born); }
        return BinaryPrimitives.ReadUInt64LittleEndian(SHA256.HashData(buffer.GetBuffer().AsSpan(0,(int)buffer.Length)));
    }
}
