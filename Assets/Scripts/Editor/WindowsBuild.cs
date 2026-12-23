using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Final Project > Build Windows (zip)
// Builds the game for Windows into Build/CCU Campus Life/ and packs it as Build/CCU_Campus_Life_Windows.zip,
// ready to attach to a GitHub release.
public static class WindowsBuild
{
    const string Folder = "Build/CCU Campus Life";
    const string Exe = Folder + "/CCU Campus Life.exe";
    const string Zip = "Build/CCU_Campus_Life_Windows.zip";

    [MenuItem("Final Project/Build Windows (zip)")]
    public static void BuildAndZip()
    {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        Directory.CreateDirectory(Folder);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Campus3D.unity" },
            locationPathName = Exe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("Windows build failed: " + report.summary.result);
            return;
        }

        // leave out Unity's debug-symbol folder; players don't need it
        foreach (var dir in Directory.GetDirectories(Folder, "*_BurstDebugInformation_DoNotShip"))
            Directory.Delete(dir, true);
        foreach (var dir in Directory.GetDirectories(Folder, "*_BackUpThisFolder_ButDontShipItWithYourGame"))
            Directory.Delete(dir, true);

        if (File.Exists(Zip)) File.Delete(Zip);
        ZipFile.CreateFromDirectory(Folder, Zip, System.IO.Compression.CompressionLevel.Optimal, true);
        long mb = new FileInfo(Zip).Length / (1024 * 1024);
        Debug.Log("Windows build ready: " + Path.GetFullPath(Zip) + " (" + mb + " MB)");
        EditorUtility.RevealInFinder(Zip);
    }
}
