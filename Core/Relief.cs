namespace Redoubt;

internal sealed class Relief(float datum, float scale, float[,] samples)
{
    // Modern ground elevations in metres, not surveyed 1916 positions.
    // © IGN, RGE ALTI®, 2024, Licence Ouverte 2.0. Coordinates, source and
    // interpretation of the two regular sample grids in docs/Hoehenprofile.md.
    internal static readonly Relief Beaumont = new(115, .105f, new float[,]
    {
        {134.73f,137.63f,139.56f,141.58f,143.40f,142.80f,140.30f,137.30f,133.57f,131.51f,133.94f},
        {135.43f,137.94f,139.60f,141.20f,142.62f,140.84f,139.15f,136.25f,133.28f,126.82f,130.22f},
        {134.16f,137.07f,139.65f,141.70f,141.80f,136.65f,134.90f,134.20f,131.71f,127.46f,123.61f},
        {134.32f,137.22f,139.84f,141.56f,139.51f,135.03f,126.99f,126.57f,128.62f,123.87f,117.39f},
        {134.94f,137.89f,139.93f,141.42f,139.44f,133.97f,126.21f,122.57f,123.00f,120.87f,114.60f}
    });

    internal static readonly Relief Pozieres = new(135, .11f, new float[,]
    {
        {135.55f,140.94f,142.90f,145.08f,148.91f,151.90f,153.75f,155.20f,157.26f,159.58f,159.52f},
        {140.32f,145.37f,148.44f,150.58f,151.32f,153.62f,154.60f,155.12f,157.07f,157.90f,160.75f},
        {141.78f,146.81f,149.64f,151.01f,150.10f,150.60f,150.98f,153.00f,154.26f,156.10f,158.49f},
        {142.80f,146.98f,149.38f,147.68f,146.44f,146.56f,148.90f,151.41f,152.10f,154.37f,155.88f},
        {142.91f,144.92f,145.83f,144.02f,143.90f,146.42f,146.48f,148.55f,150.03f,152.78f,153.32f}
    });

    // Monotone cubic Hermite interpolation in each direction. At a local
    // extremum the tangent vanishes, avoiding a spurious ridge or trough.
    private static float Interpolate(float a, float b, float c, float d, float t)
    {
        static float Tangent(float left, float right) =>
            left*right <= 0 ? 0 : 2*left*right/(left+right);
        float delta = c-b, start = Tangent(b-a,delta), end = Tangent(delta,d-c);
        return b + t*(start + t*(3*delta - 2*start - end + t*(start + end - 2*delta)));
    }

    internal float Height(float u, float v)
    {
        int right = samples.GetLength(1)-1, bottom = samples.GetLength(0)-1;
        float x = Math.Clamp(u,0,1)*right, y = Math.Clamp(v,0,1)*bottom;
        int i = Math.Min((int)x,right-1), j = Math.Min((int)y,bottom-1);
        float Row(int r) => Interpolate(samples[r,Math.Max(0,i-1)],samples[r,i],
            samples[r,i+1],samples[r,Math.Min(right,i+2)],x-i);
        float altitude = Interpolate(Row(Math.Max(j-1,0)),Row(j),Row(j+1),Row(Math.Min(j+2,bottom)),y-j);
        return (altitude-datum)*scale;
    }
}
