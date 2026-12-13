#include <iostream>
#include <vector>
#include <glad/glad.h>
#include <GLFW/glfw3.h>
#include <glm/glm.hpp>
#include <glm/gtc/matrix_transform.hpp>
#include <glm/gtc/type_ptr.hpp>

#include "shaderClass.h"
#include "VAO.h"
#include "VBO.h"
#include "EBO.h"
#include "RingGeometry.h"

struct AppState
{
	unsigned int width = 1000;
	unsigned int height = 800;
	int gateState = 0; // 0 = Cyan Activ, 1 = Verde Validat, 2 = Portocaliu Avertizare
	float rotationX = 15.0f;
	float rotationY = 0.0f;
	bool autoRotate = true;
	bool spacePressedLast = false;
	bool rPressedLast = false;
};

// Callback apelat automat la redimensionarea ferestrei
void framebuffer_size_callback(GLFWwindow* window, int width, int height)
{
	auto* state = static_cast<AppState*>(glfwGetWindowUserPointer(window));
	if (state)
	{
		state->width = static_cast<unsigned int>(width);
		state->height = static_cast<unsigned int>(height);
	}
	glViewport(0, 0, width, height);
}

// Procesarea input-ului de la tastatura
void processInput(GLFWwindow* window, AppState& state, float deltaTime)
{
	if (glfwGetKey(window, GLFW_KEY_ESCAPE) == GLFW_PRESS)
		glfwSetWindowShouldClose(window, true);

	if (glfwGetKey(window, GLFW_KEY_1) == GLFW_PRESS) state.gateState = 0;
	if (glfwGetKey(window, GLFW_KEY_2) == GLFW_PRESS) state.gateState = 1;
	if (glfwGetKey(window, GLFW_KEY_3) == GLFW_PRESS) state.gateState = 2;

	bool spaceNow = (glfwGetKey(window, GLFW_KEY_SPACE) == GLFW_PRESS);
	if (spaceNow && !state.spacePressedLast)
		state.gateState = (state.gateState + 1) % 3;
	state.spacePressedLast = spaceNow;

	bool rNow = (glfwGetKey(window, GLFW_KEY_R) == GLFW_PRESS);
	if (rNow && !state.rPressedLast)
		state.autoRotate = !state.autoRotate;
	state.rPressedLast = rNow;

	float rotSpeed = 60.0f * deltaTime;
	if (glfwGetKey(window, GLFW_KEY_LEFT) == GLFW_PRESS)  state.rotationY -= rotSpeed;
	if (glfwGetKey(window, GLFW_KEY_RIGHT) == GLFW_PRESS) state.rotationY += rotSpeed;
	if (glfwGetKey(window, GLFW_KEY_UP) == GLFW_PRESS)    state.rotationX += rotSpeed;
	if (glfwGetKey(window, GLFW_KEY_DOWN) == GLFW_PRESS)  state.rotationX -= rotSpeed;
}

int main()
{
	AppState state;

	// 1. Initializare GLFW
	if (!glfwInit())
	{
		std::cerr << "Eroare la initializarea GLFW!" << std::endl;
		return -1;
	}

	glfwWindowHint(GLFW_CONTEXT_VERSION_MAJOR, 3);
	glfwWindowHint(GLFW_CONTEXT_VERSION_MINOR, 3);
	glfwWindowHint(GLFW_OPENGL_PROFILE, GLFW_OPENGL_CORE_PROFILE);

	// 2. Crearea ferestrei
	GLFWwindow* window = glfwCreateWindow(state.width, state.height, "Drone Racing - Sci-Fi Holographic Gate Shader", NULL, NULL);
	if (window == NULL)
	{
		std::cerr << "Eroare la crearea ferestrei GLFW!" << std::endl;
		glfwTerminate();
		return -1;
	}
	glfwMakeContextCurrent(window);
	glfwSetWindowUserPointer(window, &state);
	glfwSetFramebufferSizeCallback(window, framebuffer_size_callback);

	// 3. Initializare GLAD
	if (!gladLoadGLLoader((GLADloadproc)glfwGetProcAddress))
	{
		std::cerr << "Eroare la initializarea GLAD!" << std::endl;
		glfwTerminate();
		return -1;
	}

	glViewport(0, 0, state.width, state.height);
	glEnable(GL_DEPTH_TEST);

	// 4. Incarcarea shaderului personalizat de inel holografic
	Shader shaderProgram("default.vert", "default.frag");

	// 5. Generare geometrie Torus 3D (64 segmente principale, 32 segmente tub)
	std::vector<float> vertices;
	std::vector<unsigned int> indices;
	generateTorus(0.8f, 0.09f, 64, 32, vertices, indices);

	// 6. Configurare VAO, VBO, EBO
	VAO VAO1;
	VAO1.Bind();

	VBO VBO1(vertices.data(), vertices.size() * sizeof(float));
	EBO EBO1(indices.data(), indices.size() * sizeof(unsigned int));

	VAO1.LinkAttrib(VBO1, 0, 3, GL_FLOAT, 8 * sizeof(float), (void*)0);                   // Pozitie
	VAO1.LinkAttrib(VBO1, 1, 3, GL_FLOAT, 8 * sizeof(float), (void*)(3 * sizeof(float))); // Normala
	VAO1.LinkAttrib(VBO1, 2, 2, GL_FLOAT, 8 * sizeof(float), (void*)(6 * sizeof(float))); // UV

	VAO1.Unbind();
	VBO1.Unbind();
	EBO1.Unbind();

	// 7. Localizarea si setarea uniformelor constante
	shaderProgram.Activate();
	GLint modelLoc      = glGetUniformLocation(shaderProgram.ID, "model");
	GLint viewLoc       = glGetUniformLocation(shaderProgram.ID, "view");
	GLint projLoc       = glGetUniformLocation(shaderProgram.ID, "projection");
	GLint timeLoc       = glGetUniformLocation(shaderProgram.ID, "u_time");
	GLint stateLoc      = glGetUniformLocation(shaderProgram.ID, "gateState");
	GLint viewPosLoc    = glGetUniformLocation(shaderProgram.ID, "viewPos");
	GLint lightPosLoc   = glGetUniformLocation(shaderProgram.ID, "lightPos");
	GLint lightColorLoc = glGetUniformLocation(shaderProgram.ID, "lightColor");

	glm::vec3 cameraPos  = glm::vec3(0.0f, 0.4f, 2.6f);
	glm::vec3 lightPos   = glm::vec3(2.0f, 3.0f, 2.0f);
	glm::vec3 lightColor = glm::vec3(1.0f, 1.0f, 1.0f);

	glUniform3fv(viewPosLoc, 1, glm::value_ptr(cameraPos));
	glUniform3fv(lightPosLoc, 1, glm::value_ptr(lightPos));
	glUniform3fv(lightColorLoc, 1, glm::value_ptr(lightColor));

	std::cout << "\n==================================================================" << std::endl;
	std::cout << "  Drone Racing - Holographic Gate Shader Activat cu Succes!" << std::endl;
	std::cout << "==================================================================" << std::endl;
	std::cout << "Comenzi interactive:" << std::endl;
	std::cout << "  [1]      : Poarta ACTIVA (Cyan Neon pulsatoriu)" << std::endl;
	std::cout << "  [2]      : Poarta TRECUTA CU SUCCES (Verde Smarald)" << std::endl;
	std::cout << "  [3]      : Poarta de AVERTIZARE (Portocaliu / Rosu)" << std::endl;
	std::cout << "  [SPACE]  : Comuta secvential starile portii" << std::endl;
	std::cout << "  [R]      : Opreste / Porneste rotirea automata" << std::endl;
	std::cout << "  [SAGETI] : Rotire interactiva pe axele X si Y" << std::endl;
	std::cout << "  [ESC]    : Inchidere aplicatie" << std::endl;
	std::cout << "==================================================================\n" << std::endl;

	float lastTime = (float)glfwGetTime();

	// 8. Bucla principala de randare
	while (!glfwWindowShouldClose(window))
	{
		float currentTime = (float)glfwGetTime();
		float deltaTime = currentTime - lastTime;
		lastTime = currentTime;

		processInput(window, state, deltaTime);

		if (state.autoRotate)
		{
			state.rotationY += 25.0f * deltaTime;
		}

		glClearColor(0.03f, 0.04f, 0.08f, 1.0f);
		glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);

		shaderProgram.Activate();

		float aspectRatio = (float)state.width / (float)(state.height > 0 ? state.height : 1);
		glm::mat4 projection = glm::perspective(glm::radians(50.0f), aspectRatio, 0.1f, 100.0f);
		glm::mat4 view = glm::lookAt(cameraPos, glm::vec3(0.0f, 0.0f, 0.0f), glm::vec3(0.0f, 1.0f, 0.0f));

		glm::mat4 model = glm::mat4(1.0f);
		model = glm::rotate(model, glm::radians(state.rotationX), glm::vec3(1.0f, 0.0f, 0.0f));
		model = glm::rotate(model, glm::radians(state.rotationY), glm::vec3(0.0f, 1.0f, 0.0f));

		glUniformMatrix4fv(modelLoc, 1, GL_FALSE, glm::value_ptr(model));
		glUniformMatrix4fv(viewLoc, 1, GL_FALSE, glm::value_ptr(view));
		glUniformMatrix4fv(projLoc, 1, GL_FALSE, glm::value_ptr(projection));
		glUniform1f(timeLoc, currentTime);
		glUniform1i(stateLoc, state.gateState);

		VAO1.Bind();
		glDrawElements(GL_TRIANGLES, (GLsizei)indices.size(), GL_UNSIGNED_INT, 0);

		glfwSwapBuffers(window);
		glfwPollEvents();
	}

	// 9. Curatare resurse
	VAO1.Delete();
	VBO1.Delete();
	EBO1.Delete();
	shaderProgram.Delete();

	glfwDestroyWindow(window);
	glfwTerminate();
	return 0;
}
