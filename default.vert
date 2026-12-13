#version 330 core

layout (location = 0) in vec3 aPos;
layout (location = 1) in vec3 aNormal;
layout (location = 2) in vec2 aTexCoord;

out vec3 FragPos;
out vec3 Normal;
out vec2 TexCoord;

uniform mat4 model;
uniform mat4 view;
uniform mat4 projection;
uniform float u_time;

void main()
{
	// Usoara pulsatie de micro-vibratie energetica pe vertecsi (GPU displacement)
	float pulse = sin(u_time * 4.0 + aPos.x * 2.0 + aPos.y * 2.0) * 0.005;
	vec3 displacedPos = aPos + aNormal * pulse;

	// Calculul pozitiei fragmentului in spatiul World
	FragPos = vec3(model * vec4(displacedPos, 1.0));

	// Matricea model contine doar rotatie pura, deci partea 3x3 pastreaza normalele unitare
	Normal = mat3(model) * aNormal;

	TexCoord = aTexCoord;

	// Transformarea finala in spatiul Clip
	gl_Position = projection * view * vec4(FragPos, 1.0);
}
