using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class CLMapShaderBundleBuilder
{
    public static void Build()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string mapRoot = Path.GetFullPath(Path.Combine(projectRoot, "..", "..", "CradleLoader", "Map"));
        string sourceShader = Path.Combine(mapRoot, "Shaders", "CLMapNoCameraFade.shader");
        string projectShader = Path.Combine(Application.dataPath, "CLMapNoCameraFade.shader");
        string outputDirectory = Path.Combine(projectRoot, "AssetBundles");
        string resourceDirectory = Path.Combine(mapRoot, "Resources");

        File.Copy(sourceShader, projectShader, true);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        AssetImporter importer = AssetImporter.GetAtPath("Assets/CLMapNoCameraFade.shader");
        importer.assetBundleName = "clmap_shaders.bundle";
        importer.SaveAndReimport();

        Directory.CreateDirectory(outputDirectory);
        BuildPipeline.BuildAssetBundles(
            outputDirectory,
            BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);

        Directory.CreateDirectory(resourceDirectory);
        string bundlePath = Path.Combine(outputDirectory, "clmap_shaders.bundle");
        File.Copy(bundlePath, Path.Combine(resourceDirectory, "clmap_shaders.bundle"), true);

        AssetBundle bundle = AssetBundle.LoadFromFile(bundlePath);
        Shader shader = bundle == null
            ? null
            : bundle.LoadAsset<Shader>("Assets/CLMapNoCameraFade.shader");
        if (shader == null)
            throw new BuildFailedException("The no-camera-fade shader was not loadable from the built bundle.");
        bundle.Unload(true);
    }
}
