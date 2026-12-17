using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    // Each child retains its own drawing commands. The parent still owns
    // visibility, layout and input. Only the current Draw callback may paint.
    private CanvasItem canvas = null!;
    private readonly MeshInstance2D fogLayer = new();
    private readonly ShaderMaterial fogMaterial = new();
    private readonly Node2D sites = new(), markers = new(), objectives = new(), effects = new();
    private readonly Node2D header = new(), groups = new(), orders = new(), deck = new(), dialogs = new();
    private readonly Node2D miniBase = new(), miniMarkers = new();
    private readonly Node2D cards = new();
    private (Vector2 Size, Redoubt.Side Side, int Barrages, Vector2 Pointer)? emptyOrders;
    private (Vector2 Size, Redoubt.Side Side, Kind? Blueprint, Kind? Hover, int Supply, bool Unlimited)? cardState;
    private BattleView? miniView;
    private Rect2 miniBounds;
    private BattleView? objectiveView;
    private (Transform3D Camera, float Zoom, Rect2 Field) objectiveProjection;

    private void SetupHudLayers()
    {
        void ConnectDraw(CanvasItem item, Action draw) => item.Draw += () => PaintLayer(item,draw);

        void Layer(Node2D layer, Action draw)
        {
            layer.Visible = false;
            hud.AddChild(layer);
            ConnectDraw(layer,draw);
        }

        ConnectDraw(hud,RefreshHud);
        fogMaterial.Shader = GD.Load<Shader>("res://Fog.gdshader");
        fogLayer.Material = fogMaterial;
        hud.AddChild(fogLayer);
        Layer(sites,DrawSites);
        Layer(markers,DrawMarkers);
        Layer(objectives,DrawObjectives);
        Layer(effects,() => { DrawEffects(); ExerciseMarkers(false); });
        Layer(header,() =>
        {
            DrawTop();
            if (Location.TrenchVictory && !Stopped) DrawCaptureNotice();
        });
        Layer(groups,DrawGroups);
        Layer(orders,() =>
        {
            if (TrainingPost is Piece school)
                DrawTraining(school);
            else
            {
                DrawOrders();
                Fill(new(0,CardDeckTop,Size.X,Deck-OrderHeading),Ink);
                Fill(new(Rail,CardDeckTop,Size.X-Rail,1),Trim);
            }
        });
        Layer(miniBase,DrawMiniBase);
        Layer(miniMarkers,DrawMiniMap);
        Layer(deck,DrawDeck);
        Layer(cards,DrawCards);
        Layer(dialogs,DrawOverlays);
    }

    private void PaintLayer(CanvasItem layer, Action draw)
    {
        canvas = layer;
        if (canvasProbe!=null)
        {
            canvasProbe.Draw(draw);
            return;
        }
        if (hudSamples == null)
        {
            draw();
            return;
        }
        long start = GC.GetAllocatedBytesForCurrentThread();
        draw();
        long delta = GC.GetAllocatedBytesForCurrentThread()-start;
        var (count,bytes) = hudSamples.GetValueOrDefault(layer);
        hudSamples[layer] = (count+1,bytes+delta);
    }

    private void RefreshHud()
    {
        UpdateGroundArea();
        bool normal = !Tactical && !Inspecting;
        if (normal) Guide = SectionGuide();
        fogLayer.Visible = !Tactical;
        if (fogLayer.Visible)
        {
            UpdateFog();
            ProjectFog();
        }
        static void Refresh(Node2D layer, bool visible)
        {
            layer.Visible = visible;
            if (visible) layer.QueueRedraw();
        }
        Refresh(sites,normal);
        Refresh(markers,normal);
        objectives.Visible = normal;
        if (normal) UpdateObjectives();
        Refresh(effects,normal);
        Refresh(header,normal);
        Refresh(groups,normal);
        orders.Visible = normal;
        if (normal)
        {
            // With no selection the only changing command is artillery stop.
            var state = (Size,Player,BarrageCount,OnOrderBar(cursor) ? cursor : Vector2.Zero);
            bool empty = session.Selection.Count==0 && expanded==null;
            if (!empty || emptyOrders!=state) orders.QueueRedraw();
            emptyOrders = empty ? state : null;
        }
        bool showMap = normal || Tactical;
        miniBase.Visible = showMap;
        if (showMap) UpdateMiniBase();
        Refresh(miniMarkers,showMap);
        bool showDeck = normal && TrainingPost==null;
        Refresh(deck,showDeck);
        cards.Visible = showDeck && (TrainingOfficer() is not Piece officer || officer.Id==constructionOfficer);
        if (cards.Visible)
        {
            var state = (Size,Player,blueprint,CardAt(cursor),view.Supply,view.UnlimitedSupply);
            if (cardState!=state) cards.QueueRedraw();
            cardState = state;
        }
        Refresh(dialogs,!normal || actions.Visible || AutonomyOpen || ConfirmingRestart);
    }

    // Panning does not change the command bar or the roster. A pointer
    // crossing a panel boundary still goes through the full refresh.
    private void RefreshField(bool cameraMoved)
    {
        if (canvasProbe?.Frozen==true) return;
        if (Inspecting || Tactical || expanded!=null || Stopped)
        {
            hud.QueueRedraw();
            return;
        }
        sites.QueueRedraw();
        markers.QueueRedraw();
        effects.QueueRedraw();
        deck.QueueRedraw();
        if (cameraMoved)
        {
            ProjectFog();
            UpdateObjectives();
        }
        if (cameraMoved || blueprint==Kind.Balloon || plotting==OrderKind.FireLine)
            miniMarkers.QueueRedraw();
    }

    private void UpdateObjectives()
    {
        var projection = (camera.Transform,camera.Size,FieldArea);
        if (objectiveView==null || objectiveProjection!=projection ||
            objectiveView.Side!=view.Side || objectiveView.Front?.Active!=view.Front?.Active ||
            !objectiveView.Control.SequenceEqual(view.Control) || !objectiveView.Captures.SequenceEqual(view.Captures))
            objectives.QueueRedraw();
        objectiveProjection = projection;
        objectiveView = view;
    }

    private void UpdateMiniBase()
    {
        var bounds = Tactical ? TacticalRect : MiniMap;
        static IEnumerable<Cell> Ruins(BattleView state) =>
            state.Houses.Where(pair=>pair.Value==0).Select(pair=>pair.Key);
        // BattleView holds snapshots. Compare with the last displayed terrain
        // even after a side switch, a restart or a period without a visible HUD.
        if (miniView==null || miniBounds!=bounds || miniView.Board!=view.Board ||
            !ReferenceEquals(miniView,view) && (miniView.Finished!=view.Finished ||
                !miniView.Breaches.SetEquals(view.Breaches) || !miniView.Wrecks.SequenceEqual(view.Wrecks) ||
                !Ruins(miniView).SequenceEqual(Ruins(view))))
            miniBase.QueueRedraw();
        miniView = view;
        miniBounds = bounds;
    }

    private void DrawOverlays()
    {
        if (Tactical)
        {
            DrawTacticalKey();
            return;
        }
        if (Inspecting)
        {
            Fill(ResultsButton, ResultsButton.HasPoint(cursor) ? new("46544f") : Ink);
            Frame(ResultsButton, Brass);
            Text("Zur Auswertung    Esc", Size.X*.5f, Size.Y-43, 16, Ivory, true);
            return;
        }
        if (actions.Visible) DrawDialog();
        if (AutonomyOpen) DrawAutonomy();
        if (ConfirmingRestart) DrawRestart();
    }
}
