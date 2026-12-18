using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Side = Redoubt.Side;

public partial class Main
{
    // Opt in per launch. Only game actions and the public changes shown by
    // DrawCaptureNotice are recorded, never raw input or enemy orders.
    private sealed class Playtest(string directory, Autonomy initial, bool scripted)
    {
        private record Capture(int Tick, string Trench, Side? Previous, Side Owner);
        private record Input(int Tick, string Action, int[] Units, string Feedback, Cell? Target, Cell? End);
        private readonly List<Capture> captures = [];
        private readonly List<Input> inputs = [];

        internal void Change(int tick, int index, Side? previous, Side owner) =>
            captures.Add(new(tick,Letter(index),previous,owner));

        internal void Record(int tick, string action, IEnumerable<int> ids, string feedback,
            Cell? target = null, Cell? end = null) =>
            inputs.Add(new(tick,action,ids.ToArray(),feedback,target,end));

        internal void Save(Session session, BattleView view, string reason)
        {
            if (view.Tick==0 && inputs.Count==0) return;
            var report = new
            {
                Scripted = scripted, Map = view.Map.Name, Player = view.Side, session.Difficulty,
                session.Match.Seed, InitialLevel = (int)initial+1, FinalLevel = (int)view.DefaultAutonomy+1,
                Battle.TicksPerSecond, view.Tick, Result = view.Finished ? view.Outcome : reason,
                FirstCapture = captures.FirstOrDefault()?.Tick,
                FirstOwnCapture = captures.FirstOrDefault(c=>c.Owner==view.Side)?.Tick,
                Takeovers = captures.Count(c=>c.Previous!=null), Captures = captures,
                Points = view.Points.Select((points,i)=>new { Trench = Letter(i), Own = points, Rival = view.RivalPoints[i] }),
                Inputs = inputs
            };
            try
            {
                Directory.CreateDirectory(directory);
                var name = $"Graben-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.json";
                var path = Path.Combine(directory,name);
                var options = new JsonSerializerOptions { WriteIndented = true,
                    Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
                File.WriteAllText(path,JsonSerializer.Serialize(report,options));
                GD.Print($"SPIELTEST {path}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                GD.PrintErr($"Spielprotokoll konnte nicht gespeichert werden – {ex.Message}");
            }
        }
    }

    private Playtest? playtest;

    private void BeginPlaytest()
    {
        if (Connection!=null || !Location.TrenchVictory || Practice || Exercise!=null || FrontMode || Stage!=null) return;
        var args = OS.GetCmdlineUserArgs();
        var path = args.FirstOrDefault(a=>a.StartsWith("--spieltest=",StringComparison.Ordinal))?.Split('=',2)[1];
        if (!string.IsNullOrWhiteSpace(path) && !args.Contains("--benchmark"))
            playtest = new(path,view.DefaultAutonomy,args.Contains("--abnahme") || args.Contains("--bedienung"));
    }

    private void EndPlaytest(string reason)
    {
        playtest?.Save(session,view,reason);
        playtest = null;
    }

    public override void _ExitTree()
    {
        Connection?.Dispose();
        session.Abort();
        EndPlaytest("Abbruch");
    }

    private void RecordInput(int tick,string action,IEnumerable<int> ids,string feedback,Cell? target=null,
        bool training=false,bool? rejected=null)
    {
        if (session.Attempt is { } run)
        {
            run.Input(training,rejected ?? feedback!="OK");
            if (run.Lesson.Start.Id==LessonBook.Leader) run.ObserveQueue(session.View);
        }
        playtest?.Record(tick,action,ids,feedback,target);
    }

    private string IssueOrder(int[] participants, OrderKind kind, int? zone = null,
        Cell? point = null, Cell? end = null,bool mini=false)
    {
        var result = session.Order(participants,kind,zone,point,end,mini);
        ConfirmOrder(session.View);
        if (zone is int target && kind==OrderKind.Capture)
        {
            if (!view.Own.Any(p=>participants.Contains(p.Id) && p.Kind.Captures()))
                result=$"Für {Letter(target)} zuerst einen Trupp wählen, der einnehmen kann.";
            else if (participants.Length<session.Selection.Count)
                result+=$"   ·   {session.Selection.Count-participants.Length} weitere nicht beteiligt";
        }
        playtest?.Record(view.Tick,zone is int i ? $"{kind} {Letter(i)}" : kind.ToString(),
            participants,result,point,end);
        return result;
    }
}
