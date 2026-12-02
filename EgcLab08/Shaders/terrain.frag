#version 330 core

// Tema, varianta B: teren colorat dupa inaltime si panta, cu ciclu zi-noapte
// (lumina directionala de la soare + lumina punctiforma de la far).

in vec3 vWorldPos;
in vec3 vNormal;

uniform vec3 uViewPos;
uniform vec3 uSunDir;        // directia SPRE soare (lumina directionala)
uniform vec3 uSunColor;
uniform vec3 uSkyColor;      // lumina ambientala (cerul)

uniform vec3 uBeaconPos;     // pozitia farului (lumina punctiforma)
uniform vec3 uBeaconColor;
uniform float uBeaconPower;

uniform float uWaterLevel;
uniform float uSnowLevel;
uniform float uRockSlope;    // sub acest dot(N, sus) apare stanca

out vec4 FragColor;

void main()
{
    vec3 N = normalize(vNormal);
    float h = vWorldPos.y;
    float flatness = N.y;     // dot(N, (0, 1, 0)): 1 = plat, 0 = vertical

    vec3 grass = vec3(0.26, 0.50, 0.19);
    vec3 rock  = vec3(0.45, 0.42, 0.39);
    vec3 snow  = vec3(0.95, 0.96, 1.00);
    vec3 sand  = vec3(0.82, 0.74, 0.52);
    vec3 water = vec3(0.08, 0.28, 0.54);

    vec3 base = grass;
    base = mix(sand, base, smoothstep(uWaterLevel + 0.03, uWaterLevel + 0.22, h));
    base = mix(rock, base, smoothstep(uRockSlope - 0.06, uRockSlope + 0.06, flatness));
    base = mix(base, snow, smoothstep(uSnowLevel - 0.15, uSnowLevel + 0.15, h) * smoothstep(0.55, 0.75, flatness));

    float shininess = 8.0;
    float ks = 0.05;
    if (h < uWaterLevel)
    {
        // Bonus: apa este plata si lucioasa (speculara puternica)
        N = vec3(0.0, 1.0, 0.0);
        base = mix(water, water * 0.45, clamp((uWaterLevel - h) * 1.1, 0.0, 1.0));
        shininess = 64.0;
        ks = 0.85;
    }

    vec3 V = normalize(uViewPos - vWorldPos);

    // Bonus: umbrele dealurilor aproximate cu lumina ambientala mai slaba in vai
    float valley = smoothstep(uWaterLevel - 0.35, uSnowLevel, h);
    float ao = mix(0.42, 1.0, valley);
    vec3 color = uSkyColor * base * (0.6 + 0.4 * N.y) * ao;

    // 1. Lumina directionala: Soarele
    vec3 L = normalize(uSunDir);
    float diffuse = max(dot(N, L), 0.0);
    float specular = diffuse > 0.0 ? pow(max(dot(N, normalize(L + V)), 0.0), 4.0 * shininess) : 0.0;
    color += (diffuse * base + ks * specular) * uSunColor;

    // 2. Lumina punctiforma: Farul / focul de tabara (cu atenuare cu distanta)
    vec3 toBeacon = uBeaconPos - vWorldPos;
    float d = length(toBeacon);
    vec3 Lb = toBeacon / max(d, 0.0001);
    float att = 1.0 / (1.0 + 0.35 * d + 0.22 * d * d);
    float diffB = max(dot(N, Lb), 0.0);
    float specB = diffB > 0.0 ? pow(max(dot(N, normalize(Lb + V)), 0.0), 4.0 * shininess) : 0.0;
    color += (diffB * base + ks * specB) * uBeaconColor * uBeaconPower * att;

    FragColor = vec4(color, 1.0);
}