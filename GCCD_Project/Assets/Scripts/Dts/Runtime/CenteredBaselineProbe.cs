#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using GCCD.Dts.Recognition;
namespace GCCD.Dts
{
    public sealed class CenteredBaselineProbe:MonoBehaviour
    {
        // Real ClientWebSocket and original JSON serializer; this server owns no wearable.
        sealed class PlayerServer:IDisposable
        {
            readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);
            readonly CancellationTokenSource lifetime=new CancellationTokenSource();
            public readonly ConcurrentQueue<string> Messages=new ConcurrentQueue<string>();
            public WebSocket Socket;public string Error="";public Uri Address;
            public PlayerServer(){listener.Start();Address=new Uri("ws://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/v2/feedbacks");_ = Run();}
            async Task Run()
            {
                try{
                    using(var client=await listener.AcceptTcpClientAsync()){
                        var stream=client.GetStream();var bytes=new System.Collections.Generic.List<byte>();var one=new byte[1];
                        while(bytes.Count<8192){if(await stream.ReadAsync(one,0,1,lifetime.Token)==0)throw new IOException("Missing handshake");bytes.Add(one[0]);if(bytes.Count>=4&&Encoding.ASCII.GetString(bytes.Skip(bytes.Count-4).ToArray())=="\r\n\r\n")break;}
                        string headers=Encoding.ASCII.GetString(bytes.ToArray());string key=headers.Split(new[]{"\r\n"},StringSplitOptions.None).Single(s=>s.StartsWith("Sec-WebSocket-Key:",StringComparison.OrdinalIgnoreCase)).Split(':')[1].Trim();
                        string accept;using(var sha=SHA1.Create())accept=Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                        var reply=Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "+accept+"\r\n\r\n");await stream.WriteAsync(reply,0,reply.Length,lifetime.Token);
                        Socket=WebSocket.CreateFromStream(stream,true,null,TimeSpan.FromSeconds(30));
                        var status=Encoding.UTF8.GetBytes("{\"ConnectedDeviceCount\":1,\"ConnectedPositions\":[\"Vest\"]}");await Socket.SendAsync(new ArraySegment<byte>(status),WebSocketMessageType.Text,true,lifetime.Token);
                        var buffer=new byte[65536];
                        while(Socket.State==WebSocketState.Open){int length=0;WebSocketReceiveResult result;do{result=await Socket.ReceiveAsync(new ArraySegment<byte>(buffer,length,buffer.Length-length),lifetime.Token);if(result.MessageType==WebSocketMessageType.Close)return;length+=result.Count;}while(!result.EndOfMessage);Messages.Enqueue(Encoding.UTF8.GetString(buffer,0,length));}
                    }
                }catch(Exception e){if(!lifetime.IsCancellationRequested)Error=e.ToString();}
            }
            public void Dispose(){lifetime.Cancel();Socket?.Abort();listener.Stop();}
        }
        [Serializable] sealed class WireDot{public int Index,Intensity;}
        [Serializable] sealed class WireFrame{public int DurationMillis,Position;public WireDot[] DotPoints;}
        [Serializable] sealed class WireRequest{public string Type,Key;public WireFrame Frame;}
        [Serializable] sealed class WireMessage{public WireRequest[] Submit;}
        [Serializable] sealed class EventRecord{public Vector3[] source_positions;public bool[] source_suppressed;public Vector3 observer_position;public float observer_yaw;public int suppression_theta;}
        static void Check(bool ok,string message){if(!ok)throw new Exception("CENTERED_BASELINE_FAIL: "+message);}
        IEnumerator Start(){yield return null;yield return null;var run=Run();while(true){bool next;try{next=run.MoveNext();}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);yield break;}if(!next)break;yield return run.Current;}EditorApplication.Exit(0);}
        IEnumerator Run()
        {
            var owner=GetComponent<ExperimentPlatform>();var ui=GetComponent<UIDocument>().rootVisualElement;
            var boundaryMap=new MissionMapView{OpenArena=true,Interactive=true};boundaryMap.style.width=300;boundaryMap.style.height=300;ui.Add(boundaryMap);
            var boundaryResponse=new MissionLocationResponse();boundaryResponse.Begin(12);int picks=0;
            boundaryMap.Picked=(x,z)=>{Check(boundaryResponse.Toggle(x,z),"visible minimap position accepts mark");boundaryResponse.Clear();picks++;};
            yield return null;yield return null;
            var box=boundaryMap.contentRect;float mapSize=Mathf.Min(box.width-44,box.height-44);float left=box.x+(box.width-mapSize)/2,top=box.y+(box.height-mapSize)/2;
            foreach(float u in new[]{0f,.5f,1f})foreach(float v in new[]{0f,.5f,1f})Check(boundaryMap.SelectAt(new Vector2(left+u*mapSize,top+v*mapSize)),"all minimap boundaries are clickable");
            Check(picks==9&&!boundaryMap.SelectAt(new Vector2(left-1,top)),"map edges inclusive and outside rejected");boundaryMap.RemoveFromHierarchy();
            Check(ui.Q<Button>("startExperiment")!=null&&ui.Q("studyMode")==null&&ui.Q("defenseOptions")==null&&ui.Q("startMission")==null&&ui.Q<Button>("openSurvivalMode")!=null,"experiment start remains separate from game mode");
            using(var server=new PlayerServer())using(var local=new LocalPlayerClient(server.Address)){
                var adapter=(BhapticsAdapter)typeof(ExperimentPlatform).GetField("haptics",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(owner);
                var field=typeof(BhapticsAdapter).GetField("local",BindingFlags.Instance|BindingFlags.NonPublic);((LocalPlayerClient)field.GetValue(adapter)).Dispose();field.SetValue(adapter,local);
                local.BeginConnect();double until=Time.realtimeSinceStartupAsDouble+5;
                while(!local.VestConnected&&Time.realtimeSinceStartupAsDouble<until)yield return null;
                Check(local.VestConnected,"real loopback WebSocket handshake and vest status: "+server.Error);
                owner.DataRootOverride=Path.GetFullPath("../.test-build/centered-baseline/"+Guid.NewGuid().ToString("N"));double now=1000;owner.Clock=()=>now;
                var c=ExperimentPlatform.MainStudyDefaults();c.participant_id="TECHNICAL_TEST";c.threat_trials_per_angle=2;c.minimum_threats_per_event=2;c.maximum_threats_per_event=12;c.auto_exit_after_flush=false;c.notes="LOOPBACK SERVER TEST; no wearable output; not participant or efficacy data";
                c.haptic_duration_ms=350;
                Check(owner.StartMainExperiment(c),owner.Error);var m=GetComponent<MissionDemo>();m.Clock=()=>now;
                for(int i=0;i<60&&m.MainSession==null;i++)yield return null;
                Check(m.MainSession!=null&&m.Physical,"physical request path selected");
                for(int i=0;i<12;i++){
                    Check(Mathf.Abs(m.transform.position.x)<.001&&Mathf.Abs(m.transform.position.z)<.001,"player at world origin");
                    Vector3 before=m.transform.position;for(int k=0;k<20;k++)m.StepMovement(Vector2.one,true,true,.05f);Check(m.transform.position==before&&!m.SetCrouched(true),"movement and crouch cannot leave center");
                    Check(m.SupplyPositions.Length==0&&m.EnemyPositions.Length==0&&!RenderSettings.fog,"no missions, drones or fog");
                    foreach(var direction in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right})Check(!Physics.Raycast(m.transform.position,direction,100,~(1<<30),QueryTriggerInteraction.Ignore),"no map walls or obstacles");
                    Check(m.MainSession.RemainingSeconds>=3&&m.MainSession.RemainingSeconds<=5,"3-5 second schedule");
                    now+=.2;m.TickMainExperiment();int shots=m.ShotsFired;m.Fire(m.transform.forward);Check(m.ShotsFired==shots+1,"gun fires before threat");
                    server.Messages.Clear();now+=m.MainSession.RemainingSeconds+.00001;m.TickMainExperiment();Check(!m.IsThreatResponse,"response hidden before playback confirmation");
                    until=Time.realtimeSinceStartupAsDouble+2;while(!server.Messages.Any(s=>s.Contains("\"frame\""))&&Time.realtimeSinceStartupAsDouble<until)yield return null;
                    var wire=server.Messages.Select(s=>JsonUtility.FromJson<WireMessage>(s)).Where(msg=>msg.Submit!=null&&msg.Submit.Any(r=>r.Type=="frame")).ToArray();Check(wire.Length==1,"exactly one simultaneous websocket message per threat event");
                    var staleStops=server.Messages.Select(s=>JsonUtility.FromJson<WireMessage>(s)).Where(msg=>msg.Submit!=null).SelectMany(msg=>msg.Submit).Where(r=>r.Type=="turnOff").Select(r=>r.Key).ToArray();
                    Check(!wire[0].Submit.Any(r=>staleStops.Contains(r.Key)),"previous stop must never target a newly emitted frame key");
                    var ack=Encoding.UTF8.GetBytes("{\"ConnectedPositions\":[\"Vest\"],\"ActiveKeys\":[\""+wire[0].Submit[0].Key+"\"]}");
                    var sending=server.Socket.SendAsync(new ArraySegment<byte>(ack),WebSocketMessageType.Text,true,CancellationToken.None);
                    until=Time.realtimeSinceStartupAsDouble+2;
                    while((!sending.IsCompleted||!m.IsThreatResponse)&&Time.realtimeSinceStartupAsDouble<until){m.TickMainExperiment();yield return null;}
                    Check(sending.Status==TaskStatus.RanToCompletion&&m.IsThreatResponse,"matching Player confirmation opens response");
                    var motors=new int[40];Check(wire[0].Submit.Length==2,"front and back together");foreach(var request in wire[0].Submit){Check(request.Type=="frame"&&request.Frame.DurationMillis==350&&request.Frame.DotPoints.Length==20,"configured350ms must reach the actual websocket frame");foreach(var dot in request.Frame.DotPoints)motors[(request.Frame.Position-201)*20+dot.Index]=dot.Intensity;}
                    Check(motors.Any(v=>v>0)&&motors.All(v=>v>=0&&v<=100),"every event has positive bounded vibration output");
                    var path=Directory.GetFiles(Path.GetDirectoryName(m.MainLogFolder),"event-*.json").OrderByDescending(File.GetLastWriteTimeUtc).First();var record=JsonUtility.FromJson<EventRecord>(File.ReadAllText(path));
                    var sources=record.source_positions.Select((p,k)=>{var d=p-record.observer_position;return new Threat("E"+(k+1),true,true,true,p.x,p.y,p.z,d.magnitude,Angles.Bearing(d.x,d.z,record.observer_yaw));}).ToArray();
                    var expected=MissionHapticEncoding.Compose(ThreatPolicy.ApplyAngle(sources,record.suppression_theta).Kept,owner.MissionX40Profile(),record.observer_position.y,m.Strengths);Check(expected.SequenceEqual(motors),"wire output exactly matches attached baseline encoder");
                    Check(!m.CompleteThreatResponse(),"early submit cannot stop active pulse");now+=.25;Check(!m.CompleteThreatResponse(),"configured350ms pulse cannot be truncated at250ms");Check(!server.Messages.SkipWhile(s=>!s.Contains("\"frame\"")).Skip(1).Any(s=>s.Contains("turnOff")),"response view never cancels the new pulse");now+=.15;
                    if(i==0){now+=600;m.TickMainExperiment();Check(m.IsThreatResponse&&m.MainSession.CompletedCount==0,"manual response never auto advances");}
                    Check(m.CompleteThreatResponse(),"explicit response completion");yield return null;
                }
                Check(m.MainSession.CompletedCount==12&&m.MainAngleChangeCount==5&&m.ExportsReady,"all six angles and exports complete");
                var saved=JsonUtility.FromJson<StudySnapshot>(File.ReadAllText(Path.Combine(m.MainLogFolder,"session.json")));
                Check(saved.config.haptic_duration_ms==350&&saved.config.order_strategy=="random_per_session"&&saved.plan.assigned_order.Distinct().Count()==6,"saved random order and configured duration");
                string folder=m.MainLogFolder;m.Exit();yield return null;yield return null;
                c.haptic_duration_ms=1500;Check(owner.StartMainExperiment(c),"disconnect fixture starts connected");m=GetComponent<MissionDemo>();m.Clock=()=>now;for(int i=0;i<30&&m.MainSession==null;i++)yield return null;
                server.Messages.Clear();now+=m.MainSession.RemainingSeconds+.00001;m.TickMainExperiment();
                until=Time.realtimeSinceStartupAsDouble+2;while(!server.Messages.Any(s=>s.Contains("\"frame\""))&&Time.realtimeSinceStartupAsDouble<until)yield return null;
                var longer=server.Messages.Select(s=>JsonUtility.FromJson<WireMessage>(s)).Where(msg=>msg.Submit!=null).SelectMany(msg=>msg.Submit).Where(r=>r.Type=="frame").ToArray();
                Check(longer.Length==2&&longer.All(r=>r.Frame.DurationMillis==1500),"configured1500ms wire frame");
                now+=1.1;Check(!m.IsThreatResponse&&!m.CompleteThreatResponse(),"missing playback confirmation keeps response hidden");now+=1.1;m.TickMainExperiment();Check(m.MainSession.State==StudyState.Paused&&m.MainSession.CompletedCount==0,"missing playback retries without counting");m.ResumeMainExperiment();Check(m.MainSession.State==StudyState.InterTrial,"continue retries same trial");
                server.Socket.Abort();until=Time.realtimeSinceStartupAsDouble+3;while(local.VestConnected&&Time.realtimeSinceStartupAsDouble<until)yield return null;
                m.TickMainExperiment();Check(m.Physical&&m.MainSession.State==StudyState.Paused&&m.MainSession.CompletedCount==0,"lost connection pauses without a silent no-vest fallback");m.Exit();yield return null;yield return null;
                Check(ui.Q<FloatField>("studyPulseSeconds")!=null,"main screen exposes pulse duration");
                ui.Q<Toggle>("studyUseHaptics").value=false;ui.Q<IntegerField>("studyTrialsPerAngle").value=3;
                ui.Q<FloatField>("studyPulseSeconds").value=0;
                using(var invalidClick=NavigationSubmitEvent.GetPooled())ui.Q<Button>("startExperiment").SendEvent(invalidClick);
                yield return null;Check(GetComponent<MissionDemo>()==null,"invalid duration cannot start a session");
                foreach (int angle in ThreatPolicy.Conditions) ui.Q<Toggle>("angle"+angle).value = angle == 15 || angle == 90;
                ui.Q<FloatField>("studyPulseSeconds").value=.5f;ui.Q<IntegerField>("studyThreatMinimum").value=4;ui.Q<IntegerField>("studyThreatMaximum").value=4;
                ui.Q<TextField>("participantName").value="NO_VEST_UI_TEST";
                ui.Q<Button>("startExperiment").Focus();yield return null;
                using(var click=NavigationSubmitEvent.GetPooled())ui.Q<Button>("startExperiment").SendEvent(click);
                yield return null;m=GetComponent<MissionDemo>();Check(m!=null,"main screen starts the real FPS experiment: "+owner.Error+" phase="+owner.Phase);m.Clock=()=>now;for(int i=0;i<30&&m.MainSession==null;i++)yield return null;
                Check(!m.Physical&&m.MainTotalTrials==6,"main settings and explicit no vest are applied");
                now+=m.MainSession.RemainingSeconds+.00001;m.TickMainExperiment();now+=.55;
                Check(m.ResponseReady && m.ToggleResponseMarker(0,0) && m.ToggleResponseMarker(12,-10),"map accepts all marks, including one at the center");
                Check(m.CompleteThreatResponse(),"multi-mark response submits");
                string committed = Directory.GetFiles(Path.Combine(m.MainLogFolder,"journal"),"*.committed.json").Single();
                var attempt = JsonUtility.FromJson<StudyAttempt>(SessionStore.ReadCommitted(committed));
                Check(attempt.has_ground_truth && attempt.response_detected && string.IsNullOrEmpty(attempt.ground_truth_threat_id)
                    && attempt.threats.All(t=>!t.is_priority && t.priority_score==0)
                    && attempt.response_marks.Length==2 && attempt.response_marks[0].X==0
                    && attempt.response_marks[1].X==12 && attempt.response_marks[1].Z==-10,
                    "all marks are saved without designating a target or privileging the first mark");
                saved=JsonUtility.FromJson<StudySnapshot>(File.ReadAllText(Path.Combine(m.MainLogFolder,"session.json")));
                Check(saved.config.order_strategy=="random_per_session"&&saved.plan.assigned_order.OrderBy(a=>a).SequenceEqual(new double[]{15,90})&&saved.config.haptic_duration_ms==500&&saved.config.threat_trials_per_angle==3&&saved.plan.trials.All(t=>t.threats.Length==4),"main UI applies random order, event count, source count and duration");m.Exit();yield return null;
                Directory.CreateDirectory("../.test-build/centered-baseline");File.WriteAllText("../.test-build/centered-baseline/result.txt","PASS: random6 angles x2 events;350ms simultaneous front/back wire frames,1500ms long-pulse gate,500ms main UI settings with3 events per angle and4 simultaneous sources; invalid duration rejected; stale stop keys isolated; empty plane; fixed origin; separate game entry; gunfire;3-5s;manual response;CSV;NO_VEST. Local server only, no actual wearable or efficacy measurement.\n"+folder);Debug.Log("CENTERED_BASELINE_PASS "+folder);
            }
        }
    }
}
#endif
