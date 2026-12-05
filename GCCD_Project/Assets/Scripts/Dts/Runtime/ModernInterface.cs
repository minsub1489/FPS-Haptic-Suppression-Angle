using UnityEngine;
using UnityEngine.UIElements;
namespace GCCD.Dts
{
    [DisallowMultipleComponent]
    public sealed partial class ModernInterface:MonoBehaviour
    {
        UIDocument document;PanelSettings panel;ExperimentPlatform platform;VisualElement root,lobby,hud,pause,background,reticle,marker,ammoProgress;
        Label device,connectionHelp,pulse,objectives,ammo,status,pauseTitle,hapticBadge,lobbyError,threatNotice;readonly Label[] supplyMarkers=new Label[3];string pulseError="";Texture2D scrimTexture;Button testButton,confirmButton,continueButton,experimentButton;Font font;
        string rangeError = "억제각을 선택하고 최소·최대 위협 수를 입력하세요.";
        public bool Showing {get;private set;}
        public bool HasLobby {get{return lobby!=null;}}
        void Awake()
        {
            platform=GetComponent<ExperimentPlatform>();platform.SetMissionStrengths(100,80,60);
            panel=ScriptableObject.CreateInstance<PanelSettings>();panel.scaleMode=PanelScaleMode.ScaleWithScreenSize;panel.referenceResolution=new Vector2Int(1600,900);panel.match=.5f;panel.themeStyleSheet=Resources.Load<ThemeStyleSheet>("Realism/UI/DefaultTheme");
            document=gameObject.AddComponent<UIDocument>();document.panelSettings=panel;document.sortingOrder=100;
            root=document.rootVisualElement;root.name="operator-interface";root.AddToClassList("screen");root.pickingMode=PickingMode.Ignore;
            var style=Resources.Load<StyleSheet>("Realism/UI/Operator");if(style)root.styleSheets.Add(style);
            string family=System.Array.Find(new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR","Arial"},x=>System.Array.IndexOf(Font.GetOSInstalledFontNames(),x)>=0);
            font=family==null?Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"):Font.CreateDynamicFontFromOSFont(family,22);root.style.unityFontDefinition=FontDefinition.FromFont(font);
            BuildLobby();BuildHud();BuildMaps();BuildResults();BuildDirectionTest();BuildPresentation();BuildMainStudyView();BuildSurvivalView();
        }
        VisualElement Element(VisualElement parent,string classes){var e=new VisualElement();foreach(var c in classes.Split(' '))e.AddToClassList(c);parent.Add(e);return e;}
        Label Label(VisualElement parent,string value,string classes){var l=new Label(value);foreach(var c in classes.Split(' '))l.AddToClassList(c);parent.Add(l);return l;}
        Button Button(VisualElement parent,string value,System.Action action,string classes){var b=new Button(action){text=value};foreach(var c in classes.Split(' '))b.AddToClassList(c);parent.Add(b);return b;}
        void BuildHud()
        {
            hud=Element(root,"hud");hud.pickingMode=PickingMode.Ignore;
            var objective=Element(hud,"objectives");Label(objective,"CENTERED EXPERIMENT","eyebrow accent");Label(objective,"중앙 고정 실험","objective-title");objectives=Label(objective,"","objective-detail");
            hapticBadge=Label(hud,"","haptic-badge");threatNotice=Label(hud,"","threat-notice");
            for(int i=0;i<3;i++)supplyMarkers[i]=Label(hud,"","supply-marker");
            reticle=Element(hud,"reticle");Element(reticle,"cross-top");Element(reticle,"cross-bottom");Element(reticle,"cross-left");Element(reticle,"cross-right");marker=Label(hud,"×","hit-marker");
            var weapon=Element(hud,"weapon-hud");Label(weapon,"AKM  /  7.62","eyebrow");ammo=Label(weapon,"30","ammo");ammoProgress=Element(weapon,"reload-bar");status=Label(weapon,"R  재장전","small muted");
            Label(hud,"중앙 고정  ·  마우스 회전  ·  좌클릭 발사  ·  R 재장전  ·  ESC 일시정지","hud-controls");
            pause=Element(hud,"pause-overlay");var panel=Element(pause,"pause-content");Label(panel,"EXPERIMENT CONTROL","eyebrow accent");pauseTitle=Label(panel,"일시정지","pause-title");continueButton=Button(panel,"실험 계속",()=>GetComponent<MissionDemo>().SetPaused(false),"button primary");Button(panel,"메인으로 돌아가기",()=>GetComponent<MissionDemo>().Exit(),"button secondary");
            foreach(var e in hud.Query<VisualElement>().ToList())e.pickingMode=PickingMode.Ignore;
            pause.pickingMode=PickingMode.Position;foreach(var b in pause.Query<Button>().ToList())b.pickingMode=PickingMode.Position;
        }
        void Update()
        {
            var mission=GetComponent<MissionDemo>();bool game=mission&&mission.HasWorld;
            bool home=platform.enabled&&platform.Phase==TrialPhase.Setup&&!platform.AdvancedVisible;
            Showing=home||game;root.style.display=Showing?DisplayStyle.Flex:DisplayStyle.None;lobby.style.display=home?DisplayStyle.Flex:DisplayStyle.None;hud.style.display=game?DisplayStyle.Flex:DisplayStyle.None;
            if(home){experimentButton.text="\uC2E4\uD5D8 \uC2DC\uC791    \u2192";device.text=platform.ConnectionReady?"●  조끼 연결됨":"○  조끼 연결 대기";device.EnableInClassList("connected",platform.ConnectionReady);connectionHelp.text=platform.ConnectionReady?"Player 자동 연결  ·  로그인 불필요":"Player에서 조끼를 연결하세요. 조끼 없이도 플레이할 수 있습니다.";testButton.SetEnabled(true);pulse.text=string.IsNullOrEmpty(pulseError)?platform.PulseStatus:pulseError;pulse.style.display=pulse.text.StartsWith("짧은 진동을 보내")?DisplayStyle.None:DisplayStyle.Flex;confirmButton.style.display=DisplayStyle.None;lobbyError.text=string.IsNullOrEmpty(rangeError)?platform.Error:rangeError;lobbyError.style.display=string.IsNullOrEmpty(lobbyError.text)?DisplayStyle.None:DisplayStyle.Flex;}
            if (RefreshSurvival(mission, home)) return;
            if(game){
                var points=mission.SupplyPositions;for(int i=0;i<3;i++){
                    bool visible=i<points.Length;Vector3 v=visible?GetComponent<Camera>().WorldToViewportPoint(points[i]):Vector3.zero;visible=visible&&v.z>0&&v.x>0&&v.x<1&&v.y>0&&v.y<1;
                    supplyMarkers[i].style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
                    if(visible){supplyMarkers[i].style.left=Length.Percent(v.x*100);supplyMarkers[i].style.top=Length.Percent((1-v.y)*100);float distance=Vector3.Distance(transform.position,points[i]);supplyMarkers[i].text=distance<3?"[E] 회수":"◇  "+Mathf.RoundToInt(distance)+" m";}
                }
                threatNotice.text=mission.OutputText;threatNotice.style.display=string.IsNullOrEmpty(threatNotice.text)?DisplayStyle.None:DisplayStyle.Flex;
                objectives.text="\uC2DC\uD589  "+(mission.MainSession?.CompletedCount??0)+" / "+mission.MainTotalTrials+"\n\uC911\uC559 \uACE0\uC815 \u00B7 \uC704\uCE58 \uC751\uB2F5 \uC2E4\uD5D8";ammo.text=mission.Ammo.ToString("D2")+"  /  30";status.text=mission.IsReloading?"재장전 중…":(mission.IsCrouched?"앉음  ·  ":"")+"R  재장전";ammoProgress.style.display=mission.IsReloading?DisplayStyle.Flex:DisplayStyle.None;reticle.style.opacity=mission.IsAiming?.15f:.8f;marker.style.display=mission.HitMarker?DisplayStyle.Flex:DisplayStyle.None;pause.style.display=mission.IsPaused&&!mission.MapVisible?DisplayStyle.Flex:DisplayStyle.None;pauseTitle.text=mission.IsComplete?"실험 완료":"일시정지";continueButton.style.display=mission.IsComplete?DisplayStyle.None:DisplayStyle.Flex;hapticBadge.text=(mission.Physical?"HAPTICS  ●":"HAPTICS  OFF")+"   /   본 실험";}
        }
        void LateUpdate(){var m=GetComponent<MissionDemo>();if(m&&m.IsSurvival)return;RefreshMaps(m,m&&m.HasWorld);RefreshResults(m,m&&m.HasWorld);RefreshDirectionTest();RefreshPresentation(m);RefreshMainStudy(m);}
        void OnDestroy(){if(document)Destroy(document);if(panel)Destroy(panel);if(font)Destroy(font);if(scrimTexture)Destroy(scrimTexture);}
    }
}
