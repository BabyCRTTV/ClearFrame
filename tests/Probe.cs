using System;
using System.IO;
using ClearFrame;

// Integration entry point for the same inspection and save routines used by the window.
class Probe
{
    static int Main(string[] args)
    {
        try
        {
            var engine = new Engine(Path.GetFullPath(args[0]));
            Console.WriteLine(engine.Inspect(Path.GetFullPath(args[1])).Summary);
            Console.WriteLine(engine.Clean(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]),
                args.Length > 3 ? (CameraMode)Enum.Parse(typeof(CameraMode), args[3]) : CameraMode.Remove));
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
}
