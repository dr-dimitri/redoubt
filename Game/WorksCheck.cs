using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

internal sealed partial class Landscape
{
    internal void CheckFittings()
    {
        var pit = Course(Vector2.Zero,[]);
        if (pit.Count==0 || !pit[pit.Count/2].At.IsZeroApprox() ||
            pit.Any(p=>!p.Tangent.IsEqualApprox(Vector2.Down)))
            throw new Exception("Leiter in einzelnem Grabenfeld ohne Ausrichtung");
        var ladders = scenery.Single(s=>s.Prefix=="Ladder").Batches.ToHashSet();
        var walls = scenery.Single(s=>s.Prefix=="Revetment").Batches.ToHashSet();
        var openings = parts.Values.SelectMany(g=>g)
            .Where(p=>ladders.Contains(p.Slot.Batch)).Select(p=>p.Pose.AffineInverse()).ToArray();
        foreach (var cell in map.Board.Trenches)
        {
            int expected = !map.Board.Ladders.Contains(cell) ? 0 :
                map.ObjectiveTrench(cell) && map.Board.TrenchLinks(cell).Count()<=2 ? 2 : 1;
            var fittings = parts[cell];
            if (fittings.Count(p=>ladders.Contains(p.Slot.Batch))!=expected ||
                fittings.Count(p=>p.Fill)!=1 || fittings.Any(p=>p.Pose.Basis.Determinant()<=0))
                throw new Exception($"Grabenausstattung bei {cell} unvollständig");
            foreach (var panel in fittings.Where(p=>walls.Contains(p.Slot.Batch)))
            foreach (var inverse in openings)
            {
                var local = inverse*panel.Pose;
                if (local.Origin.LengthSquared()>1) continue;
                // Check the ends and the centre of the transverse beam at rung height.
                foreach (float x in new[]{-.14f,0,.14f})
                {
                    var p = local*new Vector3(x,.273f,-.018f);
                    if (Math.Abs(p.X)<.17f && Math.Abs(p.Z-.45f*p.Y)<.052f)
                        throw new Exception($"Grabenwand überdeckt Leiter bei {cell}");
                }
            }
        }
        // Keep some adjacent pieces intact. Cross both LOD thresholds while
        // the bank is broken, then reset it just as a new match would.
        var lost = map.Board.Trenches.Where((_,i)=>i%2==0).ToHashSet();
        foreach (var breaches in new[] { lost, map.Board.Trenches.Except(lost).ToHashSet(), new HashSet<Cell>() })
        {
            UpdateBanks(breaches);
            foreach (float span in new[]{2f,6f,12f})
            {
                Detail(span);
                foreach (var (prefix,meshes,batches) in scenery)
                    if (batches.Any(b=>b.Mesh!=meshes[(int)FigureMesh.Detail(span)]))
                        throw new Exception($"Falsche Detailstufe bei {prefix}");
                foreach (var (cell,group) in parts)
                {
                    bool broken = breaches.Contains(cell);
                    if (shelters.TryGetValue(cell,out var door) && door.Visible==broken)
                        throw new Exception($"Falscher Zustand des Unterstands bei {cell}");
                    foreach (var (slot,pose,fill) in group)
                    {
                        var actual = slot.Batch.GetInstanceTransform(slot.Index);
                        if (fill==broken ? !actual.IsEqualApprox(pose) : actual.Origin.Y>pose.Origin.Y-1)
                            throw new Exception($"Fehler im Graben bei {cell}, Zoom {span}");
                    }
                }
            }
        }
        GD.Print($"GRABENAUSSTATTUNG OK · {parts.Count} Felder, {ladders.Sum(b=>b.InstanceCount)} Leitern");
    }
}

public partial class Main
{
    private async Task CheckWorks(string? output)
    {
        SetProcess(false);
        SetProcessUnhandledInput(false);
        hud.Hide();
        camera.Near = 1;
        camera.Far = 24;
        landscape.CheckFittings();
        var start = session.View with { Own=[], Contacts=[] };
        Piece Item(int id,Kind kind,Cell at,Side side) => new(id,side,kind,at,kind.Info().Health);
        async Task Shot(string title,Cell at,float height,float size,Vector3 offset)
        {
            if (output==null) return;
            var center = new Vector3(at.X,Location.Grade(at.X,at.Y)+height,at.Y);
            camera.Size = size;
            camera.Position = center+offset;
            camera.LookAt(center);
            landscape.Update(view);
            landscape.Detail(size);
            troops.Update(view,false,0,size);
            await SaveFigures(output,$"{Location.Name}-{title}");
        }

        // Real rendering path, including the enemy side under observation.
        var sample = new Cell(18,12);
        foreach (var side in Enum.GetValues<Side>())
        {
            troops.Reset();
            var service = new[]{Item(20,Kind.Officer,sample,side),
                Item(21,Kind.Officer,new(17,12),side) with { Grade=1 },
                Item(22,Kind.Officer,new(19,12),side) with { Grade=2 },
                Item(23,Kind.Medic,new(18,13),side)};
            view = side==Player ? start with { Own=service } : start with { Contacts=service };
            foreach (float span in new[]{10f,5f,2f})
            {
                troops.Update(view,false,0,span);
                if (service.Select(p=>troops.InspectionModel(p.Id).Mesh).Distinct().Count()!=4)
                    throw new Exception($"Dienstgrade bei Zoom {span} nicht getrennt");
                await Shot($"Zug-{side}-{span}",sample,.22f,span,new(3,5,7));
            }
            await Shot($"Sanitaeter-{side}",new(18,13),.27f,.87f,side==Side.Blue ? new(-2,3,-7) : new(-2,3,7));
            await Shot($"Offizier-{side}",sample,.27f,.87f,new(3,4,7));
            troops.Reset();
            var buildings = new[]{ Item(17,Kind.Barracks,sample,side),Item(18,Kind.HQ,new(16,12),side),
                Item(19,Kind.Factory,new(20,12),side) with { Opposite=new(21,13) },
                Item(20,Kind.Airfield,new(23,12),side) };
            foreach (int percent in new[]{20,50,80,100})
            foreach (float span in new[]{12f,6f,2f})
            {
                var pieces = buildings.Select(p=>p with { Health=p.Health*percent/100 }).ToArray();
                view = side==Player ? start with { Own=pieces } : start with { Contacts=pieces };
                troops.Update(view,true,.016f,span);
                foreach (var building in buildings)
                {
                    var model = troops.InspectionModel(building.Id);
                    var flag = model.GetInstanceShaderParameter("ensign");
                    if (flag.VariantType!=Variant.Type.Int || flag.AsInt32()!=(int)Location.Ensign(side) ||
                        model.GetInstanceShaderParameter("drift").AsVector3().IsZeroApprox())
                        throw new Exception($"Flagge von {building.Kind} für {side} bei Zoom {span} falsch");
                }
            }
            await Shot($"Flaggen-{side}",new(17,12),.51f,2.52f,new(2,4,8));
            await Shot($"Kaserne-{side}",sample,.41f,1.26f,new(4,4,8));
        }
        GD.Print($"GEBÄUDEFLAGGEN OK · {Location.Name}");
        if (output==null) return;
        troops.Reset();
        view = start;
        var ladder = Location.Board.Ladders.OrderByDescending(Location.ObjectiveTrench)
            .ThenBy(c=>Math.Abs(c.X-12)+Math.Abs(c.Y-13)).First();
        var offset = new Vector3(-5,8,2);
        await Shot("Leiter",ladder,-.11f,1.47f,offset);
        await Shot("Graben",ladder,-.11f,4.27f,new(-5,9,4));
        view = start with { Breaches=new HashSet<Cell>{ladder} };
        await Shot("Einsturz",ladder,-.11f,1.47f,offset);
        foreach (var type in new[]{Kind.Wire,Kind.Sandbags})
        {
            troops.Reset();
            Cell[] cells = [new(17,12),sample,new(19,12),new(19,13),new(18,11)];
            view = start with { Own=cells.Select((c,i)=>Item(30+i,type,c,Player)).ToArray() };
            await Shot(type.ToString(),sample,.154f,2.23f,new(4,4,8));
        }
        troops.Reset();
        view = start with { Own=[Item(30,Kind.Balloon,sample,Player)] };
        await Shot("Ballon",sample,2.07f,1.85f,new(1,3,8));
        troops.Reset();
        view = start with { Own=[Item(30,Kind.Pioneer,sample,Player)] };
        await Shot("Pioniere",sample,.25f,.81f,new(5,3,4));
    }
}
