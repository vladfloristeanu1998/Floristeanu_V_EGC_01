using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc;

/// <summary>
/// Tema, varianta B: teren procedural (fBm) cu ciclu zi-noapte, lumină direcțională (soare)
/// și lumină punctiformă (far), tranziție Tween între orele zilei și obiect scalat neuniform.
/// </summary>
public sealed class TerrainScene : Scene
{
    private const string AdvanceHourAction = "ora următoare (+6h, Tween)";
    private const string RegenerateTerrainAction = "generează teren nou";
    private const string ToggleDayCycleAction = "ciclu zi-noapte: pornit / oprit";

    private const int GridCells = 128;       // peste 100 x 100 celule
    private const float TerrainSize = 12.0f;
    private const float DayDuration = 45.0f; // o zi = 45 s de joc (interval cerut: 30-60 s)

    private Material _terrainMaterial = null!;
    private Material _rockMaterial = null!;
    private Mesh _terrainMesh = null!;
    private SceneObject _terrain = null!;
    private SceneObject _sunSphere = null!;
    private SceneObject _beaconLamp = null!;
    private SceneObject _beaconBase = null!;

    private int _seed = 1337;
    private float _hour = 9.5f;              // ora curentă în [0, 24)
    private bool _autoCycle = true;
    private Tween? _hourTween;
    private Vector3 _beaconPos;

    public override string Name => "tema B: teren";

    public override IEnumerable<string> ActionNames => new[]
    {
        AdvanceHourAction,
        RegenerateTerrainAction,
        ToggleDayCycleAction,
    };

    public override string Status =>
        $"ora {FormatHour(_hour)} ({DescribePeriod(_hour)}) | ciclu {(_autoCycle ? "pornit" : "oprit")} | seed #{_seed}";

    protected override void Load(Input input)
    {
        CameraPosition = new Vector3(0.0f, 5.2f, 9.8f);
        CameraTarget = new Vector3(0.0f, 0.35f, 0.0f);

        input.Bind(AdvanceHourAction, Keys.T);
        input.Bind(RegenerateTerrainAction, Keys.Space);
        input.Bind(ToggleDayCycleAction, Keys.M);

        // Materialul terenului: folosește phong.vert + terrain.frag
        _terrainMaterial = AddMaterial("teren", "phong.vert", "terrain.frag")
            .Param("uWaterLevel", -0.45f, 0.45f, 0.0f)
            .Param("uSnowLevel", 0.30f, 1.35f, 0.78f)
            .Param("uRockSlope", 0.40f, 0.95f, 0.74f)
            .Param("uBeaconPower", 0.0f, 4.0f, 1.8f);

        // Material Phong standard pentru piedestalul scalat neuniform (verificare uNormalMatrix)
        _rockMaterial = AddMaterial("stâncă", "phong.vert", "phong.frag");
        _rockMaterial.Uniforms.Set("uKa", 0.18f);
        _rockMaterial.Uniforms.Set("uKd", 0.85f);
        _rockMaterial.Uniforms.Set("uKs", 0.35f);
        _rockMaterial.Uniforms.Set("uShininess", 24.0f);

        // Terenul procedural 128 x 128 celule
        _terrainMesh = AddMesh(BuildTerrainMesh(_seed));
        _terrain = AddObject("teren fBm", _terrainMesh, _terrainMaterial);

        Light.Orbiting = false;

        // Soarele vizibil pe cer (lumina direcțională)
        Mesh sunMesh = AddMesh(Shapes.Sphere(0.38f, 20, 12));
        _sunSphere = AddObject("soare", sunMesh);
        _sunSphere.ShowNormals = false;

        // Piedestalul farului: obiect scalat neuniform (uNormalMatrix)
        Mesh rockMesh = AddMesh(Shapes.Sphere(0.28f, 32, 16));
        _beaconBase = AddObject("stâncă far (scalare neuniformă)", rockMesh, _rockMaterial);
        _beaconBase.Transform.Scale = new Vector3(0.75f, 0.22f, 0.50f);
        _beaconBase.Tint = new Color4(0.45f, 0.44f, 0.48f, 1.0f);

        // Sfera luminoasă a farului (lumina punctiformă)
        Mesh lampMesh = AddMesh(Shapes.Sphere(0.08f, 16, 8));
        _beaconLamp = AddObject("far", lampMesh);
        _beaconLamp.ShowNormals = false;
        _beaconLamp.Tint = new Color4(1.0f, 0.72f, 0.3f, 1.0f);

        PlaceBeaconOnPeak();
        UpdateLightingUniforms();
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);

        // Declanșare tranziție lină (Tween) spre +6 ore la apăsarea tastei T
        if (input.WasPressed(AdvanceHourAction))
        {
            float targetHour = _hour + 6.0f;
            _hourTween = Tween.Float(_hour, targetHour, 1.8f, Easing.EaseInOut);
            ConsolePanel.PrintMessage($"tranziție Tween spre ora {FormatHour(targetHour % 24.0f)}");
        }

        // Regenerare teren nou cu alt seed la apăsarea tastei Space
        if (input.WasPressed(RegenerateTerrainAction))
        {
            _seed += 97;
            _terrainMesh = ReplaceMesh(_terrainMesh, BuildTerrainMesh(_seed));
            PlaceBeaconOnPeak();
            ConsolePanel.PrintMessage($"teren nou generat (seed #{_seed}, {_terrainMesh.VertexCount} vârfuri)");
        }

        // Pornire / oprire avans automat al timpului zilei
        if (input.WasPressed(ToggleDayCycleAction))
        {
            _autoCycle = !_autoCycle;
            ConsolePanel.PrintMessage($"ciclu zi-noapte: {(_autoCycle ? "pornit" : "oprit")}");
        }

        // Actualizare oră folosind timpul de JOC (dt)
        if (_hourTween != null && !_hourTween.IsFinished)
        {
            _hourTween.Update(dt);
            _hour = WrapHour(_hourTween.Scalar);
        }
        else if (_autoCycle)
        {
            _hour = WrapHour(_hour + (24.0f / DayDuration) * dt);
        }

        UpdateLightingUniforms();
    }

    public override IEnumerable<string> Describe()
    {
        foreach (string line in base.Describe()) yield return line;
        yield return $"Teren          : {GridCells} × {GridCells} celule ({_terrainMesh.VertexCount} vârfuri), seed #{_seed}";
        yield return $"Ora zilei      : {FormatHour(_hour)} ({DescribePeriod(_hour)}), ciclu {(_autoCycle ? "pornit" : "oprit")}";
        yield return $"Far (punctif.) : poziția ({_beaconPos.X:0.0}, {_beaconPos.Y:0.0}, {_beaconPos.Z:0.0})";
    }

    // --- Iluminare zi-noapte ---------------------------------------------------------------

    private void UpdateLightingUniforms()
    {
        // 6:00 = răsărit (0 rad), 12:00 = amiază (pi/2), 18:00 = apus (pi), 0:00 = miezul nopții (3pi/2)
        float sunAngle = (_hour - 6.0f) / 24.0f * 2.0f * MathF.PI;
        Vector3 sunDir = Vector3.Normalize(new Vector3(
            MathF.Cos(sunAngle),
            MathF.Sin(sunAngle),
            -0.35f * MathF.Sin(sunAngle)
        ));

        float sunHeight = sunDir.Y; // [-1, 1]
        float dayFactor = Math.Clamp((sunHeight + 0.12f) / 0.40f, 0.0f, 1.0f);
        float horizonGlow = MathF.Exp(-MathF.Pow(sunHeight / 0.17f, 2.0f))
                          * Math.Clamp((sunHeight + 0.25f) / 0.25f, 0.0f, 1.0f);

        // Culoarea soarelui: alb-cald la amiază, portocaliu intens la orizont, 0 noaptea
        Vector3 noonSun = new(1.0f, 0.97f, 0.90f);
        Vector3 sunsetSun = new(1.0f, 0.45f, 0.16f);
        Vector3 sunColor = Vector3.Lerp(noonSun, sunsetSun, horizonGlow) * dayFactor;

        // Lumina ambientală (cerul): luminoasă ziua, caldă la apus, slabă și rece noaptea
        Vector3 nightSky = new(0.06f, 0.09f, 0.18f);
        Vector3 daySky = new(0.42f, 0.52f, 0.68f);
        Vector3 sunsetSky = new(0.46f, 0.30f, 0.28f);
        Vector3 skyColor = Vector3.Lerp(nightSky, daySky, dayFactor);
        skyColor = Vector3.Lerp(skyColor, sunsetSky, horizonGlow * 0.65f);

        // Farul luminează mai puternic noaptea
        float nightBoost = Easing.Lerp(1.65f, 0.35f, dayFactor);
        Vector3 beaconColor = new Vector3(1.0f, 0.65f, 0.25f) * nightBoost;

        _terrainMaterial.Uniforms.Set("uSunDir", sunDir);
        _terrainMaterial.Uniforms.Set("uSunColor", sunColor);
        _terrainMaterial.Uniforms.Set("uSkyColor", skyColor);
        _terrainMaterial.Uniforms.Set("uBeaconPos", _beaconPos);
        _terrainMaterial.Uniforms.Set("uBeaconColor", beaconColor);

        // Poziționăm discul solar pe cer, dincolo de marginea terenului
        _sunSphere.Transform.Position = sunDir * 6.5f;
        _sunSphere.Visible = sunDir.Y > -0.15f;
        Vector3 sunDiskColor = Vector3.Lerp(new Vector3(1.0f, 0.96f, 0.82f), new Vector3(1.0f, 0.42f, 0.12f), horizonGlow);
        _sunSphere.Tint = new Color4(sunDiskColor.X, sunDiskColor.Y, sunDiskColor.Z, 1.0f);

        // Sincronizăm și lumina scenei (folosită de piedestalul cu phong.frag)
        Light.Position = sunDir * 18.0f;
        Light.Color = sunColor + skyColor * 0.45f;
    }

    /// <summary>Caută un punct ridicat din zona centrală a terenului unde așează farul și piedestalul.</summary>
    private void PlaceBeaconOnPeak()
    {
        float bestY = -10.0f;
        Vector3 bestPos = new(0.0f, 0.5f, 0.0f);

        for (float z = -3.2f; z <= 3.2f; z += 0.25f)
        {
            for (float x = -3.2f; x <= 3.2f; x += 0.25f)
            {
                float y = SampleHeight(x, z, _seed);
                if (y > bestY)
                {
                    bestY = y;
                    bestPos = new Vector3(x, y, z);
                }
            }
        }

        _beaconBase.Transform.Position = bestPos + new Vector3(0.0f, 0.02f, 0.0f);
        _beaconPos = bestPos + new Vector3(0.0f, 0.12f, 0.0f);
        _beaconLamp.Transform.Position = _beaconPos;
    }

    // --- Generare teren cu zgomot fBm în C# ------------------------------------------------

    private static Mesh BuildTerrainMesh(int seed) =>
        Shapes.HeightField(TerrainSize, GridCells, (x, z) => SampleHeight(x, z, seed));

    private static float SampleHeight(float x, float z, int seed)
    {
        // Coordonate scalate pentru forme de relief naturale (lacuri, câmpii, dealuri, creste)
        float nx = x * 0.34f + 11.3f;
        float nz = z * 0.34f - 7.1f;

        float n = Fbm(nx, nz, octaves: 6, seed: seed);
        // Redistribuire ușoară pentru a accentua crestele și a păstra văi largi
        float shaped = MathF.Pow(Math.Clamp(n, 0.0f, 1.0f), 1.35f);
        return shaped * 1.95f - 0.52f;
    }

    private static float Fbm(float x, float z, int octaves, int seed)
    {
        float sum = 0.0f;
        float amplitude = 0.5f;
        float frequency = 1.0f;
        float norm = 0.0f;

        for (int i = 0; i < octaves; i++)
        {
            sum += amplitude * ValueNoise2D(x * frequency, z * frequency, seed + i * 1013);
            norm += amplitude;
            frequency *= 2.03f;
            amplitude *= 0.5f;
        }
        return sum / norm;
    }

    private static float ValueNoise2D(float x, float z, int seed)
    {
        int x0 = (int)MathF.Floor(x);
        int z0 = (int)MathF.Floor(z);
        float fx = x - x0;
        float fz = z - z0;

        // Interpolare Hermite (smoothstep)
        float u = fx * fx * (3.0f - 2.0f * fx);
        float v = fz * fz * (3.0f - 2.0f * fz);

        float a = Hash2D(x0, z0, seed);
        float b = Hash2D(x0 + 1, z0, seed);
        float c = Hash2D(x0, z0 + 1, seed);
        float d = Hash2D(x0 + 1, z0 + 1, seed);

        return Easing.Lerp(Easing.Lerp(a, b, u), Easing.Lerp(c, d, u), v);
    }

    private static float Hash2D(int x, int z, int seed)
    {
        uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0x00FFFFFFu) / (float)0x01000000;
    }

    private static float WrapHour(float h)
    {
        h %= 24.0f;
        return h < 0.0f ? h + 24.0f : h;
    }

    private static string FormatHour(float h)
    {
        int hours = (int)MathF.Floor(h);
        int minutes = (int)MathF.Floor((h - hours) * 60.0f);
        return $"{hours:00}:{minutes:00}";
    }

    private static string DescribePeriod(float h) => h switch
    {
        >= 5.5f and < 8.5f => "răsărit",
        >= 8.5f and < 16.5f => "zi",
        >= 16.5f and < 19.5f => "apus",
        _ => "noapte",
    };
}