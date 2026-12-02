#version 330 core

// Iluminarea PHONG: aceeasi formula ca in lit.vert, calculata pentru fiecare FRAGMENT,
// cu normala interpolata (sectiunea 5.2).

in vec3 vWorldPos;
in vec3 vNormal;
in vec3 vBase;

uniform vec3 uLightPos;
uniform vec3 uLightColor;
uniform vec3 uViewPos;
uniform vec3 uAttenuation;   // P6*: (kc, kl, kq); (1, 0, 0) = fara atenuare (tasta G)
uniform bool uBlinn;         // P6*: Blinn-Phong in loc de Phong (tasta B)

uniform float uKa;
uniform float uKd;
uniform float uKs;
uniform float uShininess;

out vec4 FragColor;

void main()
{
    // TODO 8.4: modelul Phong pe fragment (ambientala + difuza + speculara)
    vec3 N = normalize(vNormal);
    vec3 L = normalize(uLightPos - vWorldPos);
    vec3 V = normalize(uViewPos - vWorldPos);
    vec3 R = reflect(-L, N);

    float diffuse = max(dot(N, L), 0.0);
    float specular = diffuse > 0.0 ? pow(max(dot(R, V), 0.0), uShininess) : 0.0;

    vec3 color = uKa * vBase + (uKd * diffuse * vBase + uKs * specular) * uLightColor;

    // Raspuns intrebare P4:
    // Fara normalize(vNormal), pe sfera 8 x 4 pata speculara (si luminozitatea) scade vizibil in
    // mijlocul fiecarui triunghi, aparand mai slaba/estompata in interiorul fetelor.
    // Explicatie: interpolarea liniara a unor vectori unitari cu directii diferite produce in interiorul
    // triunghiului un vector cu lungimea strict mai mica decat 1 (||vNormal|| < 1, minim in centrul fetei).
    // Deoarece produsul scalar dot(N, L) si vectorul reflectat R depind direct de lungimea lui N,
    // o normala ne-normalizata micsoreaza artificial atat componenta difuza, cat si pe cea speculara.

    // TODO 8.6* (facultativ): (a) cu uBlinn = true, specular = pow(max(dot(N, H), 0.0), 4.0 * uShininess),
    //   unde H = normalize(L + V); (b) atenuarea 1 / (kc + kl * d + kq * d * d), cu (kc, kl, kq) = uAttenuation,
    //   aplicata componentelor difuza si speculara (sectiunea 6).

    FragColor = vec4(color, 1.0);
}
