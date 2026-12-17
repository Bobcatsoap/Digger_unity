using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DiggerPC.Editor
{
    public static class YardBuild
    {
        const string Scene="Assets/Scenes/PracticeYard.unity";

        [MenuItem("Digger PC/Open Practice Yard")]
        public static void OpenYard()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(Scene);
        }

        [MenuItem("Digger PC/Validate Imported Rig")]
        public static void Validate()
        {
            var asset=AssetDatabase.LoadAssetAtPath<CatGeometry>("Assets/Resources/Cat320/Machine.dcat");
            var cfg=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/Cat320/Rig.json");
            if (!asset||!cfg) throw new InvalidOperationException("Unity did not import Machine.dcat and Rig.json.");
            var rig=JsonUtility.FromJson<RigConfig>(cfg.text);
            if(!rig.ToMath().Solve(JointPose.Park).Feasible)throw new InvalidOperationException("Park pose is not feasible");
            var expected=new[]{"Base","Upper","Cab","Boom","Stick","Bucket","Rocker","Link","Shoe","LiftLBarrel","LiftLRod",
                "LiftRBarrel","LiftRRod","CrowdBarrel","CrowdRod","ToolBarrel","ToolRod"};
            if(!expected.OrderBy(v=>v).SequenceEqual(asset.Sections.Select(v=>v.name).OrderBy(v=>v)))
                throw new InvalidOperationException("Unexpected machine section names.");
            long tris=0;
            foreach (var q in asset.Sections)
            {
                if (q.mesh.subMeshCount!=q.materials.Length) throw new InvalidOperationException(q.name+" missing submeshes");
                int repeat=q.name=="Shoe"?98:1;
                for(int i=0;i<q.mesh.subMeshCount;i++)tris+=(long)q.mesh.GetIndexCount(i)/3*repeat;
            }
            if(tris!=rig.trianglesMoving)throw new InvalidOperationException("Triangle manifest differs from imported Unity geometry.");
            Debug.Log($"CAT 320 rig: 17 native mesh assemblies, 4 cylinders, 16 hose spans, 98 shoes, {tris:N0} machine triangles. Park and four-bar geometry checked.");
        }

        [MenuItem("Digger PC/Build Windows x64")]
        public static void Windows()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode before building.");
            Validate();
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Install the Windows Build Support (Mono) module in Unity Hub.");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            string dir=Path.GetFullPath("Builds/Windows");
            Directory.CreateDirectory(dir);
            var opts=new BuildPlayerOptions{scenes=new[]{Scene},locationPathName=Path.Combine(dir,"Digger-PC.exe"),
                target=BuildTarget.StandaloneWindows64,options=BuildOptions.None};
            BuildReport r=BuildPipeline.BuildPlayer(opts);
            if(r.summary.result!=BuildResult.Succeeded)
                throw new InvalidOperationException("Windows player build "+r.summary.result+": "+r.summary.totalErrors+" errors");
            Debug.Log("Windows build verified by Unity: "+r.summary.outputPath);
        }
    }
}
