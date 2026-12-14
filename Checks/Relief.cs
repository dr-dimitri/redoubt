using Redoubt;

internal static class ReliefChecks
{
    public static void Run()
    {
        foreach (var map in Somme.Maps)
        {
            var variant = Somme.TrenchMaps.Single(m=>m.Name==map.Name);
            float At(int i,int j) => map.Grade((map.Board.Width-1)*i/10f,(map.Board.Height-1)*j/4f);
            void Expect(int i, int j, float metres)
            {
                float height = map.IsVillage ? (metres-135)*.11f : (metres-115)*.105f;
                if (Math.Abs(At(i,j)-height)>.0001f)
                    throw new InvalidOperationException($"{map.Name} · Höhenpunkt ({i},{j})");
            }
            if (map.IsVillage)
            {
                Expect(0,0,135.55f);
                Expect(5,0,151.90f);
                Expect(10,0,159.52f);
                Expect(0,2,141.78f);
                Expect(5,2,150.60f);
                Expect(10,2,158.49f);
                Expect(3,4,144.02f);
            }
            else
            {
                Expect(0,0,134.73f);
                Expect(4,0,143.40f);
                Expect(10,0,133.94f);
                Expect(0,2,134.16f);
                Expect(4,2,141.80f);
                Expect(10,2,123.61f);
                Expect(10,4,114.60f);
            }
            // The common surface is continuous even at the edge of a patch
            // and stays inside the four measured heights that surround it.
            for (int j=0; j<4; j++)
            for (int i=0; i<10; i++)
            {
                float[] corners = [At(i,j),At(i+1,j),At(i,j+1),At(i+1,j+1)];
                float min = corners.Min(), max = corners.Max();
                for (int y=0; y<=16; y++)
                for (int x=0; x<=16; x++)
                {
                    float u = (map.Board.Width-1)*(i+x/16f)/10, v = (map.Board.Height-1)*(j+y/16f)/4;
                    float h = map.Grade(u,v);
                    if (!float.IsFinite(h) || h<min-.0001f || h>max+.0001f || h!=variant.Grade(u,v) ||
                        Math.Abs(h-map.Grade(u-.01f,v))>.002f || Math.Abs(h-map.Grade(u,v-.01f))>.002f)
                        throw new InvalidOperationException($"{map.Name} · Interpolation bei {u}/{v}");
                }
            }
            foreach (var cell in map.Board.Cells())
            {
                float cut = variant.ObjectiveTrench(cell) ? Scenario.TrenchDepth : 0;
                if (Math.Abs(variant.Elevation(cell)-map.Elevation(cell)+cut)>.0001f)
                    throw new InvalidOperationException($"{map.Name} · Abweichung im Grabenmodus bei {cell}");
            }
        }
        Console.WriteLine("Höhenprofile, Kartenränder und gemeinsame Oberfläche beider Varianten bestanden.");
    }
}
