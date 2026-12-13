#ifndef RING_GEOMETRY_H
#define RING_GEOMETRY_H

#include <vector>
#include <cmath>

inline void generateTorus(float majorRadius, float minorRadius, int mainSegments, int tubeSegments,
	std::vector<float>& vertices, std::vector<unsigned int>& indices)
{
	const float PI = 3.14159265359f;

	for (int i = 0; i <= mainSegments; ++i)
	{
		float uNorm = (float)i / (float)mainSegments;
		float u = uNorm * 2.0f * PI;
		float cosU = cosf(u);
		float sinU = sinf(u);

		for (int j = 0; j <= tubeSegments; ++j)
		{
			float vNorm = (float)j / (float)tubeSegments;
			float v = vNorm * 2.0f * PI;
			float cosV = cosf(v);
			float sinV = sinf(v);

			// Coordonate pozitie in spatiul 3D (x, y, z)
			float x = (majorRadius + minorRadius * cosV) * cosU;
			float y = (majorRadius + minorRadius * cosV) * sinU;
			float z = minorRadius * sinV;

			// Vectorul normal al suprafetei (nx, ny, nz)
			float nx = cosV * cosU;
			float ny = cosV * sinU;
			float nz = sinV;

			// Coordonate parametrice UV pentru efecte procedurale in shader
			// u: de-a lungul circumferintei inelului [0, 1]
			// v: de jur-imprejurul tubului [0, 1]
			float tu = uNorm;
			float tv = vNorm;

			// 0..2: Pozitie
			vertices.push_back(x);
			vertices.push_back(y);
			vertices.push_back(z);

			// 3..5: Normala
			vertices.push_back(nx);
			vertices.push_back(ny);
			vertices.push_back(nz);

			// 6..7: Coordonate UV
			vertices.push_back(tu);
			vertices.push_back(tv);
		}
	}

	// Generare indici pentru triunghiuri
	for (int i = 0; i < mainSegments; ++i)
	{
		for (int j = 0; j < tubeSegments; ++j)
		{
			int first = i * (tubeSegments + 1) + j;
			int second = first + tubeSegments + 1;

			indices.push_back(first);
			indices.push_back(second);
			indices.push_back(first + 1);

			indices.push_back(second);
			indices.push_back(second + 1);
			indices.push_back(first + 1);
		}
	}
}

#endif
