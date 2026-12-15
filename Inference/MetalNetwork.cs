using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Redoubt.Inference;

// The fused Metal kernel implements exactly the graph exported by learn.py.
// Reject other layouts, operators, coefficients or metadata before dispatch.
// The template hash covers every byte except the four raw float tensors.
internal sealed class MetalNetwork : IBackend
{
    private const string Template="465b1b6aa5f2a581fb79de0070edbe761ec13e97f41328b3570340fe6adff9f7";
    private readonly IntPtr handle;

    internal MetalNetwork(Model model)
    {
        if (RuntimeInformation.ProcessArchitecture!=Architecture.Arm64 || !OperatingSystem.IsMacOS())
            throw new PlatformNotSupportedException();
        var graph=(byte[])model.Graph.Clone();
        var weights=new float[434];
        int start=0;
        // hidden.weight, hidden.bias, heads.weight, heads.bias in ONNX v1.
        foreach (var (offset,count) in new[]{(744,384),(2301,16),(2391,32),(2539,2)})
        {
            Buffer.BlockCopy(graph,offset,weights,start*sizeof(float),count*sizeof(float));
            Array.Clear(graph,offset,count*sizeof(float));
            start+=count;
        }
        if (Convert.ToHexStringLower(SHA256.HashData(graph))!=Template || !weights.All(float.IsFinite))
            throw new InvalidDataException("Unbekannter Metal-Graph");
        handle=CreateNetwork(weights);
        if (handle==IntPtr.Zero) throw new InvalidOperationException("Metal nicht verfügbar");
    }

    internal static double Compare(IBackend cpu,IBackend gpu)
    {
        var input=new float[24*32];
        for (int i=0;i<input.Length;i++) input[i]=(i*37%97-48)/23f;
        Array.Copy(input,0,input,24,24);
        var a=cpu.Run(input).Check(32);
        var b=gpu.Run(input).Check(32);
        double error=a.Logits.Concat(a.Values).Zip(b.Logits.Concat(b.Values),(x,y)=>Math.Abs(x-y)).Max();
        if (error>2e-5 || a.Logits[0]!=a.Logits[1] || b.Logits[0]!=b.Logits[1])
            throw new InvalidDataException("Abweichende Metal-Bewertung");
        return error;
    }

    public Scores Run(float[] input)
    {
        int count=input.Length/24;
        if (count is <1 or >32 || input.Length!=count*24) throw new ArgumentOutOfRangeException(nameof(input));
        var logits=new float[count];
        var values=new float[count];
        double ms=RunNetwork(handle,input,count,logits,values);
        if (ms<0 || !double.IsFinite(ms)) throw new InvalidOperationException("Metal-Berechnung fehlgeschlagen");
        return new(logits,values,ms);
    }

    public void Dispose() => FreeNetwork(handle);

    [DllImport("RedoubtMetal")] private static extern IntPtr CreateNetwork(float[] weights);
    [DllImport("RedoubtMetal")] private static extern double RunNetwork(IntPtr handle,float[] input,
        int count,[Out] float[] logits,[Out] float[] values);
    [DllImport("RedoubtMetal")] private static extern void FreeNetwork(IntPtr handle);
}
