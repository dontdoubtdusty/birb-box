using BirbEngine;
using Raylib_cs;

// Picture sheets of models without starting the game, into out/ (gitignored). From this folder:
//   dotnet run -- sculpt         the storybook birds (SculptSheet.cs)
//   dotnet run -- prop <name>    a thing in the room: mug or radio (PropSheet.cs)
string outDir = Path.Combine(Assets.ProjectFolder ?? throw new DirectoryNotFoundException("Run this from inside the project."), "tools", "BirbCheck", "out");
Directory.CreateDirectory(outDir);

Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
Raylib.InitWindow(400, 300, "BirbCheck");
bool made = args switch
{
    ["sculpt"] or [] => SculptSheet.Render(outDir),
    ["prop", string name] => PropSheet.Render(outDir, name),
    _ => false,
};
Raylib.CloseWindow();
if (!made) Console.WriteLine($"Nothing made. Sheets: sculpt, prop <{string.Join(" or ", PropSheet.Names)}>");
return made ? 0 : 1;
