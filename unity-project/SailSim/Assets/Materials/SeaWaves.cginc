// The same waves as WaterSurface.SampleHeight, so that the boat floats on what is drawn.
#ifndef SAILSIM_SEA_WAVES
#define SAILSIM_SEA_WAVES

#define SEA_WAVES 10

float4 _SeaWaves[SEA_WAVES]; // Direction (x, z), waves per metre in radians, amplitude.
float _SeaPhases[SEA_WAVES];
sampler2D _SeaShelter;
float4 _SeaShelterArea; // Corner (x, z) and one over the size. Zero when there is no shelter.

// Same as ShelterMap.Sample.
float SeaShelter(float2 p)
{
    float2 at = (p - _SeaShelterArea.xy) * _SeaShelterArea.zw;
    bool outside = _SeaShelterArea.z <= 0 || any(at < 0) || any(at > 1);
    return outside ? 1 : tex2Dlod(_SeaShelter, float4(at, 0, 0)).r;
}

// Fades each wave out where the mesh or the pixels are too coarse for it.
float SeaFade(float waveNumber, float distance, float coarseness)
{
    return saturate(2.0 - distance * coarseness * waveNumber);
}

// Returns the slopes along x and z, the height, and how sharply the crest bends.
float4 SeaWave(float2 p, float distance, float coarseness)
{
    float4 sum = 0;
    for (int i = 0; i < SEA_WAVES; i++)
    {
        float4 w = _SeaWaves[i];
        float a = w.w * SeaFade(w.z, distance, coarseness);
        float s, c;
        sincos(dot(w.xy, p) * w.z - _SeaPhases[i], s, c);
        float steep = a * w.z;
        // Peaked crests and flat troughs.
        sum.z += a * (s - 0.5 * steep * (c * c - s * s));
        sum.xy += w.xy * (steep * c * (1 + 2 * steep * s));
        sum.w += steep * s;
    }
    return sum * SeaShelter(p);
}
#endif
