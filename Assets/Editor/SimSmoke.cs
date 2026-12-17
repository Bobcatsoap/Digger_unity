using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace DiggerPC.Editor
{
    // Runs against the actual scene with the imported assets, not a stand-in mesh.
    [InitializeOnLoad]
    static class SimSmoke
    {
        const string Key="DiggerPC.PlaySmoke";
        static SimSmoke() => EditorApplication.playModeStateChanged+=Changed;
        [MenuItem("Digger PC/Play Smoke Checks")]
        static void Menu() => Start();
        public static void Start()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop the active Play Mode before running the scene checks.");
            YardBuild.Validate();
            EditorSceneManager.OpenScene("Assets/Scenes/PracticeYard.unity");
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool(Key,false))return;
            EditorApplication.delayCall+=Check;
        }
        static void Check()
        {
            SessionState.SetBool(Key,false);
            bool ok=false;
            try
            {
                var yard=UnityEngine.Object.FindAnyObjectByType<YardSimulator>();
                if(!yard||!yard.Ready||!yard.CurrentPose.Feasible)throw new InvalidOperationException("Yard scene, import, or start pose failed.");
                var start=yard.MachinePosition;var tool=yard.WorkTool;
                for(int i=0;i<180;i++)yard.Advance(.01f,1,0,1,1,-1,1);
                if (Vector3.Distance(yard.MachinePosition,start)<.8f||
                    Mathf.Abs(yard.SwingAngle)<10f||Vector3.Distance(yard.WorkTool,tool)<.9f||!yard.CurrentPose.Feasible)
                    throw new InvalidOperationException("Live track, swing, or implement did not move safely.");
                yard.ResetMachine();
                if(Vector3.Distance(yard.MachinePosition,start)>.001f || Mathf.Abs(yard.SwingAngle)>.001f)
                    throw new InvalidOperationException("Reset did not restore motion state.");
                ok=true;
                Debug.Log("CAT320_PLAY_SMOKE_OK");
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                EditorApplication.ExitPlaymode();
                if(Application.isBatchMode)
                {
                    var rc=ok?0:1;
                    EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredEditMode)EditorApplication.Exit(rc);};
                }
            }
        }
    }
}
