#version 330

// The storybook birds (BirdSculptDrawing.cs). Paired with hologram.fs.
// A bird's body, neck and head are one skin. Each corner's vertex color alpha says how much it follows the head,
// so turning the head bends the neck smoothly instead of opening a seam. The other parts have the turn set to 0.

// Input vertex attributes
in vec3 vertexPosition;
in vec2 vertexTexCoord;    // two more color zones: x cap or shoulder, y vent or feather edges (read in hologram.fs)
in vec3 vertexNormal;
in vec4 vertexColor;    // r marking, g pale belly, b baked shadow (all read in hologram.fs), a follows the head

// Input uniform values
uniform mat4 mvp;
uniform mat4 matModel;
uniform mat4 matNormal;
uniform vec3 neck;        // the point the head turns around, in birb units
uniform vec3 headAxis;    // the line it turns around (unit length)
uniform float headAngle;  // how far, in radians
uniform vec3 headMove;    // how far the head is moved as well (the pigeon bob)

// Output to fragment shader
out vec3 fragPosition;
out vec2 fragTexCoord;
out vec4 fragColor;
out vec3 fragNormal;
out vec3 restPos;    // the spot on the model before it is posed, so the feather marks stay put on the bird

// Turns v around headAxis
vec3 turned(vec3 v, float angle)
{
    float c = cos(angle);
    return v * c + cross(headAxis, v) * sin(angle) + headAxis * dot(headAxis, v) * (1.0 - c);
}

void main()
{
    // Each corner turns by its own share of the angle, so the neck keeps its thickness even when the head turns far back
    float angle = headAngle * vertexColor.a;
    vec3 position = neck + turned(vertexPosition - neck, angle) + headMove * vertexColor.a;
    vec3 normal = turned(vertexNormal, angle);

    // fragPosition is in scene space, like hologram.vs
    fragPosition = vec3(matModel * vec4(position, 1.0));
    fragTexCoord = vertexTexCoord;
    restPos = vertexPosition;
    fragColor = vertexColor;
    fragNormal = normalize(vec3(matNormal * vec4(normal, 0.0)));

    gl_Position = mvp * vec4(position, 1.0);
}
