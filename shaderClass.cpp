#include "shaderClass.h"
#include <fstream>
#include <iostream>

std::string get_file_contents(const char* filename)
{
	std::ifstream in(filename, std::ios::binary);
	if (in)
	{
		std::string contents;
		in.seekg(0, std::ios::end);
		contents.resize(in.tellg());
		in.seekg(0, std::ios::beg);
		in.read(&contents[0], contents.size());
		in.close();
		return contents;
	}
	std::cerr << "Nu s-a putut deschide fisierul de shader: " << filename << std::endl;
	return "";
}

static GLuint compileShader(GLenum type, const char* source, const char* filename)
{
	GLuint shader = glCreateShader(type);
	glShaderSource(shader, 1, &source, NULL);
	glCompileShader(shader);

	GLint hasCompiled;
	char infoLog[1024];
	glGetShaderiv(shader, GL_COMPILE_STATUS, &hasCompiled);
	if (hasCompiled == GL_FALSE)
	{
		glGetShaderInfoLog(shader, 1024, NULL, infoLog);
		std::cerr << "EROARE COMPILARE SHADER (" << filename << "):\n" << infoLog << std::endl;
	}
	return shader;
}

Shader::Shader(const char* vertexFile, const char* fragmentFile)
{
	std::string vertexCode = get_file_contents(vertexFile);
	std::string fragmentCode = get_file_contents(fragmentFile);

	GLuint vertexShader = compileShader(GL_VERTEX_SHADER, vertexCode.c_str(), vertexFile);
	GLuint fragmentShader = compileShader(GL_FRAGMENT_SHADER, fragmentCode.c_str(), fragmentFile);

	ID = glCreateProgram();
	glAttachShader(ID, vertexShader);
	glAttachShader(ID, fragmentShader);
	glLinkProgram(ID);

	GLint hasCompiled;
	char infoLog[1024];
	glGetProgramiv(ID, GL_LINK_STATUS, &hasCompiled);
	if (hasCompiled == GL_FALSE)
	{
		glGetProgramInfoLog(ID, 1024, NULL, infoLog);
		std::cerr << "EROARE LINKARE SHADER PROGRAM:\n" << infoLog << std::endl;
	}

	glDeleteShader(vertexShader);
	glDeleteShader(fragmentShader);
}

void Shader::Activate()
{
	glUseProgram(ID);
}

void Shader::Delete()
{
	glDeleteProgram(ID);
}
