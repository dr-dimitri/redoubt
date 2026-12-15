using Microsoft.ML.OnnxRuntime;

namespace Redoubt.Inference;

internal sealed class OnnxCpu : IBackend
{
    private readonly InferenceSession session;
    private readonly RunOptions run;
    private static readonly string[] inputs=["options"], outputs=["logit","value"];

    internal OnnxCpu(Model model)
    {
        using var settings=new SessionOptions { IntraOpNumThreads=1, InterOpNumThreads=1 };
        session=new InferenceSession(model.Graph,settings);
        try
        {
            static bool Tensor(NodeMetadata node,params int[] shape) =>
                node.IsTensor && node.ElementType==typeof(float) && node.Dimensions.SequenceEqual(shape);
            var meta=session.ModelMetadata.CustomMetadataMap;
            if (session.InputMetadata.Count!=1 || !Tensor(session.InputMetadata["options"],-1,24) ||
                session.OutputMetadata.Count!=2 || outputs.Any(name=>!Tensor(session.OutputMetadata[name],-1)) ||
                meta["redoubt.schema"]!=TargetChoice.Version.ToString() ||
                meta["redoubt.features"]!=string.Join(',',TargetChoice.Features))
                throw new InvalidDataException("ONNX-Schema unpassend");
            run=new RunOptions();
            Run(new float[48]).Check(2);
        }
        catch
        {
            run?.Dispose();
            session.Dispose();
            throw;
        }
    }

    public Scores Run(float[] input)
    {
        using var tensor=OrtValue.CreateTensorValueFromMemory(input,[input.Length/24,24]);
        using var result=session.Run(run,inputs,[tensor],outputs);
        return new(result[0].GetTensorDataAsSpan<float>().ToArray(),
            result[1].GetTensorDataAsSpan<float>().ToArray());
    }

    public void Dispose()
    {
        run.Dispose();
        session.Dispose();
    }
}
