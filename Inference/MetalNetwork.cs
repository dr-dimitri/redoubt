using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Redoubt.Inference;

// The fused Metal kernel implements exactly the graph exported by learn.py.
// Reject other layouts, operators, coefficients or metadata before dispatch.
// The template hash covers every byte except the raw float tensors.
internal sealed class MetalNetwork : IBackend
{
    private sealed record Layout(int Width,int Hidden,string Template,(int Offset,int Count)[] Fields);
    // Export order: hidden, optional middle, heads. Each contributes weights and bias.
    private static readonly Layout[] layouts=[
        new(24,16,"465b1b6aa5f2a581fb79de0070edbe761ec13e97f41328b3570340fe6adff9f7",
            [(744,384),(2301,16),(2391,32),(2539,2)]),
        new(27,16,"8c233d8b91271370002f597da3621ba7f66d989282ad186601d7fd1368421fff",
            [(744,432),(2493,16),(2583,32),(2731,2)]),
        new(27,64,"edbbe78993bc31c671b3341eb04cc53e65cbf4833b2dfbbd7e0e5dcc9e911f15",
            [(943,1728),(7878,64),(8161,2048),(16376,32),(16530,64),(16806,2)])];
    private readonly IntPtr handle;
    private readonly int width;

    internal MetalNetwork(Model model)
    {
        if (RuntimeInformation.ProcessArchitecture!=Architecture.Arm64 || !OperatingSystem.IsMacOS())
            throw new PlatformNotSupportedException();
        width=model.Width;
        foreach (var layout in layouts.Where(l=>l.Width==model.Width))
        {
            var graph=(byte[])model.Graph.Clone();
            if (layout.Fields.Any(f=>f.Offset+f.Count*sizeof(float)>graph.Length)) continue;
            var weights=new float[layout.Fields.Sum(f=>f.Count)];
            int start=0;
            foreach (var (offset,count) in layout.Fields)
            {
                Buffer.BlockCopy(graph,offset,weights,start*sizeof(float),count*sizeof(float));
                Array.Clear(graph,offset,count*sizeof(float));
                start+=count;
            }
            if (Convert.ToHexStringLower(SHA256.HashData(graph))!=layout.Template || !weights.All(float.IsFinite))
                continue;
            handle=CreateNetwork(weights,weights.Length,width,layout.Hidden);
            if (handle==IntPtr.Zero) throw new InvalidOperationException("Metal nicht verfügbar");
            return;
        }
        throw new InvalidDataException("Unbekannter Metal-Graph");
    }

    internal static double Compare(IBackend cpu,IBackend gpu,int width)
    {
        var input=new float[width*32];
        for (int i=0;i<input.Length;i++) input[i]=(i*37%97-48)/23f;
        Array.Copy(input,0,input,width,width);
        var a=cpu.Run(input).Check(32);
        var b=gpu.Run(input).Check(32);
        double error=a.Logits.Concat(a.Values).Zip(b.Logits.Concat(b.Values),(x,y)=>Math.Abs(x-y)).Max();
        if (error>2e-5 || a.Logits[0]!=a.Logits[1] || b.Logits[0]!=b.Logits[1])
            throw new InvalidDataException("Abweichende Metal-Bewertung");
        return error;
    }

    public Scores Run(float[] input)
    {
        int count=input.Length/width;
        if (count is <1 or >32 || input.Length!=count*width) throw new ArgumentOutOfRangeException(nameof(input));
        var logits=new float[count];
        var values=new float[count];
        double ms=RunNetwork(handle,input,count,logits,values);
        if (ms<0 || !double.IsFinite(ms)) throw new InvalidOperationException("Metal-Berechnung fehlgeschlagen");
        return new(logits,values,ms);
    }

    public void Dispose() => FreeNetwork(handle);

    [DllImport("RedoubtMetal")] private static extern IntPtr CreateNetwork(float[] weights,int size,int width,int hidden);
    [DllImport("RedoubtMetal")] private static extern double RunNetwork(IntPtr handle,float[] input,
        int count,[Out] float[] logits,[Out] float[] values);
    [DllImport("RedoubtMetal")] private static extern void FreeNetwork(IntPtr handle);
}
