#version 330

// For the room and the things on the table: passes position, facing direction, and the spot in the part's own
// space on to room.fs. The part's own space is the shape before it is turned or moved, but stretched to its real
// size, so surface detail (wood grain, brushing) is the same size on every part and moves with it.

in vec3 vertexPosition;
in vec3 vertexNormal;
in vec2 vertexTexCoord;    // the hands only: x the palm side, y the vitiligo pattern (HandModel)

uniform mat4 mvp;
uniform mat4 matModel;
uniform mat4 matNormal;

out vec3 fragPosition;
centroid out vec3 fragNormal;    // centroid: read inside the triangle, or smooth edges get white specks
out vec3 objPosition;
out vec2 skinMask;

void main()
{
    vec3 stretch = vec3(length(matModel[0].xyz), length(matModel[1].xyz), length(matModel[2].xyz));
    objPosition = vertexPosition * stretch;
    skinMask = vertexTexCoord;
    fragPosition = vec3(matModel * vec4(vertexPosition, 1.0));
    fragNormal = normalize(vec3(matNormal * vec4(vertexNormal, 0.0)));
    gl_Position = mvp * vec4(vertexPosition, 1.0);
}
