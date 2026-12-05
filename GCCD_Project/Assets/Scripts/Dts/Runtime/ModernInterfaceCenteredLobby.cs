using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace GCCD.Dts
{
    public sealed partial class ModernInterface
    {
        void BuildLobby()
        {
            rangeError="";lobby=Element(root,"lobby");background=Element(lobby,"backdrop");
            var top=Element(lobby,"lobby-top");lobbyBrand=Label(top,"GCCD · CENTERED EXPERIMENT","brand");
            var content=new ScrollView();content.AddToClassList("lobby-content");lobby.Add(content);experimentSettingsView=content;
            Label(content,"위협 방향 인지 실험","hero");Label(content,"장애물 없는 평면 · 플레이어 중앙 고정 · 동시 진동","description");
            var participant=new TextField("참가자 ID"){name="participantName",value=platform.Participant,maxLength=32};content.Add(participant);
            Label(content,"진행할 각도 · 빠진 각도만 체크하세요","small muted");
            var angles = Element(content,"row");
            angles.name = "studyAngles";
            var choices = ThreatPolicy.Conditions.Select(angle => {
                var toggle = new Toggle { text = angle + "°", name = "angle" + angle, value = true };
                toggle.style.flexGrow = 1;
                angles.Add(toggle);
                return toggle;
            }).ToArray();
            var trials=new IntegerField("각도당 위협 발생 횟수"){name="studyTrialsPerAngle",value=2};
            var duration=new FloatField("진동 시간 (초)"){name="studyPulseSeconds",value=platform.ConfiguredMissionDurationMs/1000f};
            var trialRow=Element(content,"row");trialRow.Add(trials);trialRow.Add(duration);
            var total=Label(content,"총 12회 · 6개 각도 × 각도당 2회","small muted");total.name="studyTotalTrials";
            Action refreshTotal = () => {
                int count = choices.Count(choice => choice.value);
                total.text = $"총 {(long)count * trials.value}회 · {count}개 각도 × 각도당 {trials.value}회";
            };
            trials.RegisterValueChangedCallback(e => refreshTotal());
            foreach (var choice in choices) choice.RegisterValueChangedCallback(e => refreshTotal());
            Label(content,"진동 0.1~5초 · 방향/거리 확인에도 같은 시간이 적용됩니다.","small muted");
            var min=new IntegerField("동시 위협 최소 수"){name="studyThreatMinimum",value=2};
            var max=new IntegerField("동시 위협 최대 수"){name="studyThreatMaximum",value=7};
            var threatRow=Element(content,"row");threatRow.Add(min);threatRow.Add(max);
            Label(content,"발생 횟수는 각도마다 반복할 시행 수입니다. 동시 위협 수는 한 시행에 함께 나오는 위협 개수입니다.","small muted");
            duration.RegisterValueChangedCallback(e=>{try{platform.SetMissionDuration(MissionHapticEncoding.DurationFromSeconds(e.newValue));rangeError="";}catch(ArgumentException ex){rangeError=ex.Message;}});
            var seed=new IntegerField("위협 배치 시드"){name="studySeed",value=123456};
            var advancedSettings=new Foldout{text="배치 재현 설정",value=false};advancedSettings.Add(seed);content.Add(advancedSettings);
            foreach(var field in new VisualElement[]{participant,angles,trials,min,max,seed,duration}){StyleLobbyField(field);}
            var haptics=new Toggle("진동 사용 · 조끼 연결 필수"){name="studyUseHaptics",value=true};content.Add(haptics);
            var exit=new Toggle("저장 후 자동 종료"){name="studyAutoExit",value=false};content.Add(exit);
            Label(content,"선택한 각도를 무작위 순서로 연속 진행합니다. 위협은 3~5초 뒤 발생하며 위치 응답 완료 후 다음 시행으로 넘어갑니다. 조끼 없이 진행하려면 진동 사용을 끄세요.","small muted");
            var startPanel=Element(lobby,"study-start-panel");experimentStartView=startPanel;
            lobbyError=Label(startPanel,"","small");lobbyError.name="studyInputError";lobbyError.style.color=new Color(1,.43f,.42f);
            experimentButton=Button(startPanel,"실험 시작    →",()=>{
                try{
                    var config=ExperimentPlatform.MainStudyDefaults();config.participant_id=participant.value;
                    config.angles_deg=ThreatPolicy.Conditions.Where((angle,index) => choices[index].value).Select(angle => (double)angle).ToArray();
                    config.threat_trials_per_angle=trials.value;config.minimum_threats_per_event=min.value;config.maximum_threats_per_event=max.value;config.random_seed=seed.value;config.enable_haptics=haptics.value;config.auto_exit_after_flush=exit.value;config.haptic_duration_ms=MissionHapticEncoding.DurationFromSeconds(duration.value);
                    rangeError="";platform.StartMainExperiment(config);
                }catch(Exception e){rangeError=e.GetBaseException().Message;}
            },"button primary");experimentButton.name="startExperiment";
            var card=Element(lobby,"device-panel");Label(card,"HAPTIC CONNECTION","eyebrow");device=Label(card,"조끼 연결 확인 중…","device-status");connectionHelp=Label(card,"Player를 켜 두면 자동 연결합니다.","small muted");
            testButton=Button(card,"진동 · 방향/거리 확인",()=>OpenDirectionTest(),"button outline");testButton.name="openDirectionCheck";
            pulse=Label(card,"","small muted");confirmButton=Button(card,"진동 확인",()=>platform.ConfirmPulse(),"text-button");
            Button(card,"출력 중지",()=>platform.StopMissionHaptics(),"text-button muted");
            experimentCsvButton=Button(card,"CSV 저장 폴더 열기",()=>Application.OpenURL(new Uri(MissionDemo.MainDataRoot+System.IO.Path.DirectorySeparatorChar).AbsoluteUri),"button outline");experimentCsvButton.name="openLobbyCsvFolder";
            var bottom=Element(lobby,"lobby-bottom");Label(bottom,"마우스 회전 · 좌클릭 발사 · 우클릭 조준 · R 재장전 · ESC 일시정지","control-hint");
        }
    }
}
