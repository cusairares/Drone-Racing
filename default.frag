#version 330 core

out vec4 FragColor;

in vec3 FragPos;
in vec3 Normal;
in vec2 TexCoord;

// Parametri de scena si observator
uniform vec3 viewPos;
uniform vec3 lightPos;
uniform vec3 lightColor;
uniform float u_time;

// Starea portii de cursa:
// 0 = Activa (Cyan Neon), 1 = Trecuta cu succes (Verde Smarald), 2 = Avertizare / Inactiva (Portocaliu / Rosu)
uniform int gateState;

void main()
{
	vec3 norm = normalize(Normal);
	vec3 viewDir = normalize(viewPos - FragPos);
	vec3 lightDir = normalize(lightPos - FragPos);

	// 1. Definirea paletei de culori sci-fi in functie de starea portii (gateState)
	vec3 baseColor;
	vec3 neonEnergyColor;
	vec3 rimColor;

	if (gateState == 1) // Poarta validata / trecuta
	{
		baseColor = vec3(0.04, 0.25, 0.12);
		neonEnergyColor = vec3(0.15, 1.0, 0.45);
		rimColor = vec3(0.4, 1.0, 0.6);
	}
	else if (gateState == 2) // Poarta de avertizare
	{
		baseColor = vec3(0.35, 0.08, 0.04);
		neonEnergyColor = vec3(1.0, 0.35, 0.1);
		rimColor = vec3(1.0, 0.6, 0.2);
	}
	else // Poarta activa curenta (Default: Cyan / Electric Blue)
	{
		baseColor = vec3(0.05, 0.15, 0.3);
		neonEnergyColor = vec3(0.0, 0.85, 1.0);
		rimColor = vec3(0.4, 0.95, 1.0);
	}

	// 2. Iluminare Phong / Blinn-Phong
	// Componenta ambientala
	float ambientStrength = 0.25;
	vec3 ambient = ambientStrength * lightColor * baseColor;

	// Componenta difuza
	float diff = max(dot(norm, lightDir), 0.0);
	vec3 diffuse = diff * lightColor * baseColor;

	// Componenta speculara Blinn-Phong (folosind Half-way vector)
	vec3 halfwayDir = normalize(lightDir + viewDir);
	float spec = pow(max(dot(norm, halfwayDir), 0.0), 64.0);
	vec3 specular = spec * lightColor * 0.8;

	// 3. Efect Fresnel / Rim Lighting (stralucirea holografica a marginilor)
	float fresnel = pow(1.0 - max(dot(norm, viewDir), 0.0), 3.0);
	vec3 rimLighting = rimColor * fresnel * 1.6;

	// 4. Unda de energie procedurala (circula de-a lungul inelului in timp)
	// TexCoord.x reprezinta rotatia de-a lungul inelului [0, 1]
	// Multiplu exact de 2*PI (8 * 2*PI = 50.26548) pentru continuitate fara cusatura la UV = 0..1
	float ringWaves = sin(TexCoord.x * 50.26548 - u_time * 7.0);
	ringWaves = smoothstep(0.4, 1.0, ringWaves); // Fascicule clare si ascutite de energie

	// Striatii procedurale pe sectiunea transversala a inelului (TexCoord.y)
	// Multiplu exact de 2*PI (4 * 2*PI = 25.13274) pe sectiunea tubului
	float tubeStripes = abs(sin(TexCoord.y * 25.13274 + u_time * 2.0));
	tubeStripes = smoothstep(0.6, 0.95, tubeStripes);

	// Compunerea pulsului de energie
	float energyPulse = (ringWaves * 0.7 + tubeStripes * 0.3);
	// Pulsatie globala respiratorie a portii
	float globalPulse = 0.85 + 0.15 * sin(u_time * 3.5);
	vec3 energyEmission = neonEnergyColor * energyPulse * globalPulse * 1.8;

	// 5. Culoarea finala combinata
	vec3 finalColor = ambient + diffuse + specular + rimLighting + energyEmission;

	FragColor = vec4(finalColor, 1.0);
}
