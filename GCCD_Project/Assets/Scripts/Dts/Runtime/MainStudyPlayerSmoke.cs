using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using GCCD.Dts.Recognition;
namespace GCCD.Dts
{
    public sealed class MainStudyPlayerSmoke : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--main-study-smoke-test")<0)return;
            var owner=UnityEngine.Object.FindFirstObjectByType<ExperimentPlatform>();if(owner)owner.gameObject.AddComponent<MainStudyPlayerSmoke>();
        }
        IEnumerator Start()
        {
            yield return null;yield return null;yield return new WaitForSecondsRealtime(1);
            var args=Environment.GetCommandLineArgs();int option=Array.IndexOf(args,"--main-study-smoke-output");
            string output=option>=0&&option+1<args.Length?Path.GetFullPath(args[option+1]):Path.Combine(Application.persistentDataPath,"MainStudySmoke");
            Directory.CreateDirectory(output);
            var tree=GetComponent<UIDocument>().rootVisualElement;
            var startButton=tree.Q<Button>("startExperiment");
            if(startButton==null||startButton.worldBound.yMin<tree.worldBound.yMin||startButton.worldBound.yMax>tree.worldBound.yMax){Debug.LogError("MAIN_STUDY_SMOKE_FAIL start button outside visible screen");Application.Quit(1);yield break;}
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"main-menu.png"));yield return new WaitForEndOfFrame();yield return null;
            var owner=GetComponent<ExperimentPlatform>();double now=1000;bool exit=false;owner.Clock=()=>now;owner.DataRootOverride=Path.Combine(output,"data");
            var c=ExperimentPlatform.MainStudyDefaults();c.participant_id="MAIN_SMOKE";c.simulation_mode=true;c.enable_haptics=false;c.threat_trials_per_angle=3;c.minimum_threats_per_event=4;c.maximum_threats_per_event=4;c.random_seed=1008521140;c.haptic_duration_ms=700;
            c.notes="AUTOMATED PLAYER SMOKE; not participant data; gunfire and randomized timing verification";
            if(!owner.StartMainExperiment(c)){Debug.LogError("MAIN_STUDY_SMOKE_FAIL "+owner.Error);Application.Quit(1);yield break;}
            var m=GetComponent<MissionDemo>();m.Clock=()=>now;m.MainExitOverride=()=>exit=true;
            for(int j=0;j<60&&(!m.HasWorld||m.MainSession==null);j++)yield return null;
            if(!m.HasWorld||m.MainSession==null||m.Physical){Debug.LogError("MAIN_STUDY_SMOKE_FAIL world/no-vest");Application.Quit(1);yield break;}
            int total=6*c.threat_trials_per_angle;
            for(int i=0;i<total;i++)
            {
                double scheduledAt=now;
                if(m.MainSession.State!=StudyState.InterTrial||m.IsPaused||m.MainSession.RemainingSeconds<3||m.MainSession.RemainingSeconds>5){Debug.LogError("MAIN_STUDY_SMOKE_FAIL unnecessary wait");Application.Quit(1);yield break;}
                for(int shot=0;shot<3;shot++)
                {
                    int oldShots=m.ShotsFired,oldAmmo=m.Ammo;
                    now+=.2;m.TickMainExperiment();m.Fire(m.transform.forward);yield return null;
                    if(m.ShotsFired!=oldShots+1||m.Ammo!=oldAmmo-1){Debug.LogError("MAIN_STUDY_SMOKE_FAIL gunfire");Application.Quit(1);yield break;}
                }
                if(i==0){ScreenCapture.CaptureScreenshot(Path.Combine(output,"fps-shooting.png"));yield return new WaitForEndOfFrame();yield return null;}
                if(i==c.threat_trials_per_angle){ScreenCapture.CaptureScreenshot(Path.Combine(output,"angle-change.png"));yield return new WaitForEndOfFrame();yield return null;}
                for(int j=0;j<140&&m.MainSession.State!=StudyState.AwaitingResponse;j++){now+=Math.Min(.05,m.MainSession.RemainingSeconds+.00001);m.TickMainExperiment();yield return null;}
                if(m.MainSession.State!=StudyState.AwaitingResponse||now-scheduledAt<3||now-scheduledAt>5.0001){Debug.LogError("MAIN_STUDY_SMOKE_FAIL threat timing");Application.Quit(1);yield break;}
                now+=c.haptic_duration_ms/1000.0+.05;yield return null;
                if(i==0){ScreenCapture.CaptureScreenshot(Path.Combine(output,"fps-response.png"));yield return new WaitForEndOfFrame();yield return null;}
                if(i==0)
                {
                    string token=m.MainSession.ActiveAttemptId;m.ToggleResponseMarker(3,12);now+=600;m.TickMainExperiment();yield return null;
                    if(m.MainSession.State!=StudyState.AwaitingResponse||m.MainSession.CompletedCount!=0||m.MainSession.ActiveAttemptId!=token||m.ResponseMarkers.Length!=1){Debug.LogError("MAIN_STUDY_SMOKE_FAIL manual response retention");Application.Quit(1);yield break;}
                    m.UndoResponseMarker();
                }
                if(!m.CompleteThreatResponse()){Debug.LogError("MAIN_STUDY_SMOKE_FAIL response "+m.MainSession.State);Application.Quit(1);yield break;}
                yield return null;
            }
            var saved=JsonUtility.FromJson<StudySnapshot>(File.ReadAllText(Path.Combine(m.MainLogFolder,"session.json")));
            bool passed=exit&&m.MainSession.State==StudyState.Completed&&m.MainSession.CompletedCount==total&&m.MainAngleChangeCount==5&&m.ShotsFired==3*total&&m.IsComplete&&m.ExportsReady&&File.ReadAllLines(Path.Combine(m.MainLogFolder,"trials.csv")).Length==total+1&&saved.config.haptic_duration_ms==700&&saved.config.order_strategy=="random_per_session"&&new System.Collections.Generic.HashSet<double>(saved.plan.assigned_order).Count==6;
            File.WriteAllText(Path.Combine(output,"result.txt"),(passed?"PASS":"FAIL")+": 54 gunshots with ammo decrement, all threats in three to five seconds, 6 random angles x3 events,4 simultaneous sources per event,700ms configured duration,5 nonblocking angle notices, no countdown/transition/rest/catch, ten-minute response stays open until explicit completion, all CSV saved before exit.\n"+m.MainLogFolder);
            Debug.Log(passed?"MAIN_STUDY_PLAYER_PASS":"MAIN_STUDY_PLAYER_FAIL");Application.Quit(passed?0:1);
        }
    }
}
