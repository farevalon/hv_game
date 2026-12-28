using HvGame.Rules;
using HvGame.SceneData;

// <cases.json> <output file>: writes the scene of version 3 (scripts/scene_data.py calls it).
if (args.Length != 2)
{
    Console.Error.WriteLine("usage: HvGame.SceneExport <cases.json> <scene.json>");
    return 2;
}
File.WriteAllText(args[1], SceneJson.Write(SceneExport.Scene(PoolLoader.LoadFile(args[0]))));
return 0;
