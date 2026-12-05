using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
namespace GCCD.Dts
{
    // Official legacy PlayerRequest protocol. Loopback only; no cloud credentials.
    public sealed class LocalPlayerClient:IDisposable
    {
        readonly Uri endpoint;
        public LocalPlayerClient():this(new Uri("ws://127.0.0.1:15881/v2/feedbacks")){}
        internal LocalPlayerClient(Uri address){if(address==null||address.Scheme!="ws"||!address.IsLoopback)throw new ArgumentException("Loopback Player endpoint required.");endpoint=address;}
        [Serializable] class Status {public int ConnectedDeviceCount;public string[] ConnectedPositions,ActiveKeys;}
        [Serializable] class Dot {public int Index,Intensity;}
        [Serializable] class Frame {public int DurationMillis,Position,Texture;public Dot[] DotPoints;public int[] PathPoints=new int[0];}
        [Serializable] class Request {public string Type,Key;public Frame Frame;}
        [Serializable] class Message {public int[] Register=new int[0];public Request[] Submit;}
        ClientWebSocket socket;CancellationTokenSource lifetime;volatile string latest;bool connecting;Status status;
        readonly string key="gccd_"+Guid.NewGuid().ToString("N");readonly SemaphoreSlim sendLock=new SemaphoreSlim(1,1);
        long sequence;string[] activeKeys=new string[0];
        public bool VestConnected {get {Refresh();return socket!=null&&socket.State==WebSocketState.Open&&status!=null&&status.ConnectedPositions!=null&&Array.IndexOf(status.ConnectedPositions,"Vest")>=0;}}
        public bool OutputActive {get {Refresh();return socket!=null&&socket.State==WebSocketState.Open&&status?.ActiveKeys!=null&&Array.Exists(activeKeys,k=>Array.IndexOf(status.ActiveKeys,k)>=0);}}
        public void Refresh(){string s=Interlocked.Exchange(ref latest,null);if(s!=null){try{status=JsonUtility.FromJson<Status>(s);}catch(ArgumentException){status=null;}}}
        public void BeginConnect(){if(connecting||(socket!=null&&socket.State==WebSocketState.Open))return;connecting=true;Connect();}
        async void Connect()
        {
            try{status=null;latest=null;if(socket!=null)socket.Dispose();if(lifetime!=null)lifetime.Cancel();lifetime=new CancellationTokenSource();socket=new ClientWebSocket();
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){timeout.CancelAfter(1500);await socket.ConnectAsync(endpoint,timeout.Token).ConfigureAwait(false);}
                Receive(socket,lifetime.Token);
            }catch(Exception){status=null;}finally{connecting=false;}
        }
        async void Receive(ClientWebSocket client,CancellationToken token)
        {
            var bytes=new byte[65536];try{while(client.State==WebSocketState.Open&&!token.IsCancellationRequested){int offset=0;WebSocketReceiveResult r;do{r=await client.ReceiveAsync(new ArraySegment<byte>(bytes,offset,bytes.Length-offset),token).ConfigureAwait(false);if(r.MessageType==WebSocketMessageType.Close)return;offset+=r.Count;if(offset>=bytes.Length&&!r.EndOfMessage)throw new InvalidOperationException("Oversized Player status.");}while(!r.EndOfMessage);latest=Encoding.UTF8.GetString(bytes,0,offset);}}catch(Exception){try{client.Abort();}catch(ObjectDisposedException){}}
        }
        public void Submit(int[] values,int duration)
        {
            if(!VestConnected)throw new InvalidOperationException("Player에 연결된 조끼가 없습니다.");var panels=X40Layout.Split(values);
            string eventKey=key+"_"+Interlocked.Increment(ref sequence)+"_";activeKeys=new[]{eventKey+"0",eventKey+"1"};
            var requests=new Request[2];for(int side=0;side<2;side++){var dots=new Dot[20];for(int i=0;i<20;i++){int v=panels[side][i];if(v<0||v>100)throw new ArgumentException("Motor range.");dots[i]=new Dot{Index=i,Intensity=v};}requests[side]=new Request{Type="frame",Key=activeKeys[side],Frame=new Frame{DurationMillis=duration,Position=201+side,DotPoints=dots}};}
            Send(JsonUtility.ToJson(new Message{Submit=requests})).GetAwaiter().GetResult();
        }
        async Task Send(string message){using(var timeout=new CancellationTokenSource(700)){await sendLock.WaitAsync(timeout.Token).ConfigureAwait(false);try{byte[] bytes=Encoding.UTF8.GetBytes(message);await socket.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,timeout.Token).ConfigureAwait(false);}finally{sendLock.Release();}}}
        public void Stop(){var previous=activeKeys;activeKeys=new string[0];if(socket==null||socket.State!=WebSocketState.Open||previous.Length==0)return;var requests=new Request[previous.Length];for(int i=0;i<requests.Length;i++)requests[i]=new Request{Type="turnOff",Key=previous[i]};Send(JsonUtility.ToJson(new Message{Submit=requests})).GetAwaiter().GetResult();}
        public void Dispose(){try{Stop();}catch(Exception){}if(lifetime!=null)lifetime.Cancel();if(socket!=null)socket.Dispose();}
    }
}
