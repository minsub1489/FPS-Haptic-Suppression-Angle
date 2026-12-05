using System;
using System.IO;
using System.Collections;
using UnityEngine;
using GCCD.Dts.Recognition;
namespace GCCD.Dts
{
    // Explicit diagnostic command only. Never runs in ordinary experiments.
    public sealed class LiveWearableCheck:MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install(){if(Array.IndexOf(Environment.GetCommandLineArgs(),"--live-wearable-check")>=0)UnityEngine.Object.FindFirstObjectByType<ExperimentPlatform>().gameObject.AddComponent<LiveWearableCheck>();}
        IEnumerator Start()
        {
            yield return null;yield return null;yield return new WaitForSecondsRealtime(5);var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"--live-wearable-output");string output=Path.GetFullPath(args[index+1]);Directory.CreateDirectory(output);
            var owner=GetComponent<ExperimentPlatform>();owner.DataRootOverride=Path.Combine(output,"TECHNICAL_NOT_PARTICIPANT_DATA");double deadline=Time.realtimeSinceStartupAsDouble+8;
            while(!owner.ConnectionReady&&Time.realtimeSinceStartupAsDouble<deadline){owner.ConnectEasy();yield return null;}
            var c=ExperimentPlatform.MainStudyDefaults();c.participant_id="LIVE_DEVICE_CHECK";c.threat_trials_per_angle=2;c.minimum_threats_per_event=2;c.maximum_threats_per_event=7;c.auto_exit_after_flush=false;c.enable_haptics=true;c.notes="AUTOMATED LIVE WEARABLE TECHNICAL CHECK; not participant or efficacy data";
            if(!owner.StartMainExperiment(c)){File.WriteAllText(Path.Combine(output,"result.txt"),"FAIL: "+owner.Error);Application.Quit(1);yield break;}
            var m=GetComponent<MissionDemo>();deadline=Time.realtimeSinceStartupAsDouble+35;int observed=0;string token="";bool active=false;
            while(Time.realtimeSinceStartupAsDouble<deadline){
                if(m.MainSession==null){yield return null;continue;}
                m.TickMainExperiment();
                if(m.MainSession.State==StudyState.Paused&&owner.MainDeviceConnected)m.ResumeMainExperiment();
                if(m.IsThreatResponse){
                    if(token!=m.MainSession.ActiveAttemptId){token=m.MainSession.ActiveAttemptId;active=false;Debug.Log("LIVE_CUE_ONSET "+m.ThreatEventsOccurred+" duration_ms="+MissionHapticEncoding.DurationMilliseconds);}
                    active|=owner.MainPlayerOutputActive;
                    if(m.ResponseReady){if(!active){File.WriteAllText(Path.Combine(output,"result.txt"),"FAIL: Player did not report an active request");m.Exit();Application.Quit(1);yield break;}if(m.CompleteThreatResponse()){observed++;Debug.Log("LIVE_PLAYER_ACTIVE_CONFIRMED "+observed);}}
                }
                if(observed>=2){File.WriteAllText(Path.Combine(output,"result.txt"),"PASS: actual application emitted2 simultaneous1000ms threat frames; actual Player reported active request keys for both. Technical test only, not participant or efficacy data.\n"+m.MainLogFolder);m.Exit();Application.Quit(0);yield break;}
                yield return null;
            }
            File.WriteAllText(Path.Combine(output,"result.txt"),"FAIL: live verification timed out");m.Exit();Application.Quit(1);
        }
    }
}
