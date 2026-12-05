using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GCCD.Dts
{
    public sealed partial class ModernInterface
    {
        VisualElement survivalSetup, survivalStartView, survivalHud, survivalMenu;
        VisualElement experimentSettingsView, experimentStartView;
        Label lobbyBrand, survivalReadout, survivalTitle, survivalDetail, survivalSetupError;
        Button survivalNext, survivalTab, survivalPracticeButton, survivalCsvButton, experimentCsvButton;
        TextField survivalId;
        FloatField survivalPulse;
        Label survivalHealthLabel, survivalAmmo, survivalAmmoStatus;
        VisualElement survivalHealthFill, survivalHealthTrail, survivalReloadBar;
        MissionDemo healthMission;
        int healthRound, lastSurvivalHealth;
        float healthFill, healthTrail, trailDelay;
        bool survivalSetupOpen, survivalInitialized;

        void BuildSurvivalView()
        {
            survivalTab = Button(lobby.Q<VisualElement>(className:"lobby-top"), "게임 모드  →", () => {
                if (!survivalInitialized)
                {
                    survivalId.value = lobby.Q<TextField>("participantName").value;
                    survivalInitialized = true;
                }
                survivalSetupOpen = !survivalSetupOpen;
                ShowSurvivalSetupError("");
            }, "button outline");
            survivalTab.name = "openSurvivalMode";
            survivalTab.style.height = 42;
            survivalTab.style.marginTop = survivalTab.style.marginBottom = 0;

            var options = new ScrollView { name="survivalSetup" };
            options.AddToClassList("lobby-content");
            survivalSetup = options;
            lobby.Add(options);
            Label(options,"중앙 방어 생존전","hero");
            Label(options,"게임 모드 · 웨이브 대응과 생존 시간 비교","description");
            survivalId = new TextField("참가자 ID") { name="survivalParticipant", maxLength=32 };
            StyleLobbyField(survivalId);
            options.Add(survivalId);
            var modeRow = Element(options,"row");
            var mode = new DropdownField("라운드 방식", new List<string> { "0° vs 후보 각도 · A/B 균형","동시 등장 · 1라운드" }, 0);
            mode.name = "survivalMode";
            StyleLobbyField(mode);
            modeRow.Add(mode);
            var preset = new DropdownField("난이도 프리셋", new List<string> { "직접 설정","쉬움","보통","어려움" }, 0);
            StyleLobbyField(preset);
            modeRow.Add(preset);
            var comparisonCount = GameInt(options,"전체 시행 횟수 (짝수 · A[0°→억제각]·B[억제각→0°] 각 절반)",2,"survivalComparisonCount");
            var comparisonHint = Label(options,"예: 10을 입력하면 A 5회 · B 5회를 무작위 순서로 총 10회(20라운드) 연속 진행합니다.","small muted");
            mode.RegisterValueChangedCallback(_ => {
                var show = mode.index == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                comparisonCount.style.display = comparisonHint.style.display = show;
            });
            var rules = Element(options,"row");
            var angle = GameInt(rules,"진동 억제각 (°)",30,"survivalCandidate");
            var cap = GameFloat(rules,"라운드 제한 시간 (초)",180,"survivalRoundLimit");
            var counts = Element(options,"row");
            var minZombieCount = GameInt(counts,"웨이브당 최소 좀비 수",2,"survivalMinZombieCount");
            var maxZombieCount = GameInt(counts,"웨이브당 최대 좀비 수",4,"survivalMaxZombieCount");
            survivalPulse = GameFloat(options,"진동 시간 (초)",1,"survivalPulseSeconds");
            var vest = new Toggle("진동 사용 · 조끼 연결 필요") { value=true, name="survivalHaptics" };
            options.Add(vest);
            Label(options,"비교는 1~180°를 선택하세요. 단일 라운드는 무억제 0°도 선택할 수 있습니다.","small muted");

            var spawn = GameSection(options,"등장 위치와 웨이브","survivalSpawnSettings");
            var seed = GameInt(spawn,"웨이브 배치 시드",123456,"survivalSpawnSeed");
            var near = GameFloat(spawn,"최소 등장 거리 (m)",12);
            var far = GameFloat(spawn,"최대 등장 거리 (m)",24);
            var first = GameFloat(spawn,"첫 등장 (초)",3);
            var cadence = GameFloat(spawn,"웨이브 간격 (초)",7);
            var rise = GameFloat(spawn,"솟아오르는 시간 (초)",.7f);
            Label(spawn,"웨이브마다 설정한 범위에서 좀비 수를 뽑습니다. 같은 시드와 설정을 쓰면 배치가 재현됩니다.","small muted");

            var combat = GameSection(options,"체력·공격·총기","survivalCombatSettings");
            var health = GameInt(combat,"플레이어 체력",100,"survivalPlayerHealth");
            var speed = GameFloat(combat,"좀비 동작 속도",3.8f);
            var projectileSpeed = GameFloat(combat,"투사체 속도 (m/s)",12f,"survivalProjectileSpeed");
            var attack = GameInt(combat,"좀비 공격 피해",20);
            var grace = GameFloat(combat,"등장 직후 공격 유예 (초)",1);
            var attackInterval = GameFloat(combat,"좀비 공격 간격 (초)",.85f);
            var magazine = GameInt(combat,"탄창 크기",30,"survivalMagazine");
            var reserve = GameInt(combat,"예비 탄약 (-1이면 무제한)",-1);
            var reload = GameFloat(combat,"재장전 시간 (초)",1.7f);
            var fire = GameFloat(combat,"발사 간격 (초)",.13f);
            var sensitivity = GameFloat(combat,"마우스 감도",1.8f);

            var haptic = GameSection(options,"진동 세기","survivalHapticSettings");
            var nearStrength = GameInt(haptic,"가까운 위협 세기 (0~100)",100);
            var middleStrength = GameInt(haptic,"중간 거리 위협 세기 (0~100)",80);
            var farStrength = GameInt(haptic,"먼 위협 세기 (0~100)",60);
            preset.RegisterValueChangedCallback(_ => {
                if (preset.index == 0) return;
                int difficulty = preset.index;
                minZombieCount.value = difficulty==3 ? 4 : 2;
                maxZombieCount.value = difficulty==2 ? 4 : minZombieCount.value;
                near.value = difficulty==1 ? 15 : difficulty==2 ? 12 : 10;
                far.value = difficulty==1 ? 27 : 24;
                cadence.value = difficulty==1 ? 9 : difficulty==2 ? 7 : 5;
                speed.value = difficulty==1 ? 2.7f : difficulty==2 ? 3.8f : 4.8f;
                projectileSpeed.value = difficulty==1 ? 9f : difficulty==2 ? 12f : 16f;
                attack.value = difficulty==1 ? 12 : difficulty==2 ? 20 : 24;
                preset.SetValueWithoutNotify(preset.choices[0]);
            });

            survivalStartView = Element(lobby,"study-start-panel");
            survivalSetupError = Label(survivalStartView,"","small");
            survivalSetupError.style.color = new Color(1,.43f,.42f);
            ShowSurvivalSetupError("");
            Action<bool> start = practice => {
                try
                {
                    var settings = new SurvivalSettings {
                        mode=(SurvivalMode)mode.index,angle=angle.value,seed=seed.value,comparisonCount=comparisonCount.value,limit=cap.value,haptics=vest.value,
                        durationMs=MissionHapticEncoding.DurationFromSeconds(survivalPulse.value),
                        nearStrength=nearStrength.value,middleStrength=middleStrength.value,farStrength=farStrength.value,
                        nearRadius=near.value,farRadius=far.value,
                        minZombieCount=minZombieCount.value,maxZombieCount=maxZombieCount.value,
                        firstWave=first.value,
                        cadence=cadence.value,riseSeconds=rise.value,
                        health=health.value,zombieSpeed=speed.value,projectileSpeed=projectileSpeed.value,attackDamage=attack.value,
                        attackGrace=grace.value,attackInterval=attackInterval.value,
                        magazine=magazine.value,reserve=reserve.value,
                        reloadSeconds=reload.value,shotInterval=fire.value,lookSensitivity=sensitivity.value
                    };
                    platform.StartSurvival(survivalId.value.Trim(),settings,practice);
                    survivalSetupOpen = false;
                }
                catch(Exception e) { ShowSurvivalSetupError(e.GetBaseException().Message); }
            };
            Button(survivalStartView,"게임 시작    →", () => start(false),"button primary").name = "startSurvivalComparison";
            var deviceCard = lobby.Q<VisualElement>(className:"device-panel");
            survivalPracticeButton = Button(deviceCard,"연습 · 정면 좀비 한 마리", () => start(true),"button outline");
            survivalPracticeButton.name = "startSurvivalPractice";
            survivalCsvButton = Button(deviceCard,"게임 CSV 폴더 열기", () => {
                try { OpenSurvivalFolder(ExperimentPlatform.SurvivalDataRoot); }
                catch(Exception e) { ShowSurvivalSetupError(e.GetBaseException().Message); }
            }, "button outline");
            survivalCsvButton.name = "openSurvivalCsvFolder";
            SetSurvivalLobbyVisible(false);

            survivalHud = Element(root,"hud");
            survivalHud.pickingMode = PickingMode.Ignore;
            var corner = Element(survivalHud,"objectives");
            Label(corner,"게임 모드 · 중앙 방어 생존전","objective-title");
            survivalReadout = Label(corner,"","objective-detail");
            var healthTrack = Element(corner,"survival-health-track");
            healthTrack.name = "survivalHealth";
            survivalHealthTrail = Element(healthTrack,"survival-health-trail");
            survivalHealthTrail.name = "survivalHealthTrail";
            survivalHealthFill = Element(healthTrack,"survival-health-fill");
            survivalHealthFill.name = "survivalHealthFill";
            survivalHealthLabel = Label(healthTrack,"","survival-health-label");

            var weaponHud = Element(survivalHud,"weapon-hud");
            weaponHud.name = "survivalWeaponHud";
            Label(weaponHud,"AKM  /  7.62","eyebrow");
            survivalAmmo = Label(weaponHud,"","ammo");
            survivalAmmo.name = "survivalAmmo";
            survivalReloadBar = Element(weaponHud,"reload-bar");
            survivalReloadBar.name = "survivalReloadBar";
            survivalAmmoStatus = Label(weaponHud,"","small muted");
            var aim = Element(survivalHud,"reticle");
            Element(aim,"cross-top"); Element(aim,"cross-bottom"); Element(aim,"cross-left"); Element(aim,"cross-right");
            Label(survivalHud,"마우스 조준 · 좌클릭 발사 · 우클릭 정조준 · R 재장전 · ESC 일시정지","hud-controls");
            foreach (var element in survivalHud.Query<VisualElement>().ToList()) element.pickingMode = PickingMode.Ignore;

            survivalMenu = Element(survivalHud,"pause-overlay");
            var panel = Element(survivalMenu,"pause-content");
            survivalTitle = Label(panel,"","objective-title");
            survivalDetail = Label(panel,"","description");
            survivalNext = Button(panel,"", () => {
                var mission = GetComponent<MissionDemo>();
                if (mission.SurvivalBetweenRounds) mission.StartNextSurvivalRound();
                else mission.SetPaused(false);
            }, "button primary");
            survivalNext.name = "playSurvivalRound";
            Button(panel,"이 세션의 CSV 폴더 열기", () => {
                try { OpenSurvivalFolder(GetComponent<MissionDemo>().SurvivalFolder); }
                catch(Exception e) { survivalDetail.text = e.GetBaseException().Message; }
            }, "button secondary");
            Button(panel,"메인으로 돌아가기", () => GetComponent<MissionDemo>().Exit(), "button secondary");
            survivalHud.style.display = DisplayStyle.None;
        }

        static Foldout GameSection(VisualElement parent,string title,string name)
        {
            var box = new Foldout { name=name, text=title, value=false };
            box.AddToClassList("setup-details");
            parent.Add(box);
            return box;
        }

        static IntegerField GameInt(VisualElement parent,string label,int value,string name = "")
        {
            var field = new IntegerField(label) { name=name, value=value };
            StyleLobbyField(field);
            parent.Add(field);
            return field;
        }

        static FloatField GameFloat(VisualElement parent,string label,float value,string name = "")
        {
            var field = new FloatField(label) { name=name, value=value };
            StyleLobbyField(field);
            parent.Add(field);
            return field;
        }

        static void StyleLobbyField(VisualElement field)
        {
            field.AddToClassList("study-field");
            field.style.flexGrow = 1;
        }

        void ShowSurvivalSetupError(string message)
        {
            survivalSetupError.text = message;
            survivalSetupError.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void SetSurvivalLobbyVisible(bool visible)
        {
            var modeDisplay = visible ? DisplayStyle.Flex : DisplayStyle.None;
            var experimentDisplay = visible ? DisplayStyle.None : DisplayStyle.Flex;
            if (survivalSetup.style.display == modeDisplay) return;
            survivalSetup.style.display = survivalStartView.style.display = modeDisplay;
            survivalPracticeButton.style.display = survivalCsvButton.style.display = modeDisplay;
            experimentSettingsView.style.display = experimentStartView.style.display = experimentCsvButton.style.display = experimentDisplay;
            lobbyBrand.text = visible ? "GCCD · GAME MODE" : "GCCD · CENTERED EXPERIMENT";
            fieldCode.text = visible ? "GCCD / GAME MODE" : "GCCD / EXPERIMENT";
            survivalTab.text = visible ? "←  실험 모드" : "게임 모드  →";
        }

        static void OpenSurvivalFolder(string path)
        {
            Directory.CreateDirectory(path);
            Application.OpenURL(new Uri(path + Path.DirectorySeparatorChar).AbsoluteUri);
        }

        void RefreshSurvivalHealth(MissionDemo mission)
        {
            float target = Mathf.Clamp01((float)mission.SurvivalHealth / mission.SurvivalMaxHealth);
            bool newRound = healthMission != mission || healthRound != mission.SurvivalRoundNumber;
            if (newRound || mission.SurvivalHealth > lastSurvivalHealth)
            {
                healthMission = mission;
                healthRound = mission.SurvivalRoundNumber;
                healthFill = healthTrail = target;
                trailDelay = 0f;
            }
            else
            {
                float dt = Time.unscaledDeltaTime;
                if (mission.SurvivalHealth < lastSurvivalHealth) trailDelay = .27f;
                healthFill = Mathf.MoveTowards(healthFill,target,dt*2.6f);
                trailDelay -= dt;
                if (trailDelay <= 0)
                    healthTrail = Mathf.Max(healthFill,Mathf.MoveTowards(healthTrail,target,dt*.56f));
            }
            lastSurvivalHealth = mission.SurvivalHealth;
            survivalHealthFill.style.width = Length.Percent(100*healthFill);
            survivalHealthTrail.style.width = Length.Percent(100*healthTrail);
            survivalHealthLabel.text = $"체력 {mission.SurvivalHealth} / {mission.SurvivalMaxHealth}";
        }

        bool RefreshSurvival(MissionDemo mission, bool home)
        {
            SetSurvivalLobbyVisible(home && survivalSetupOpen);
            bool playing = mission && mission.IsSurvival && mission.HasWorld;
            survivalHud.style.display = playing ? DisplayStyle.Flex : DisplayStyle.None;
            if (!playing) return false;

            hud.style.display = DisplayStyle.None;
            string progressPrefix = mission.SurvivalPairCount > 1
                ? $"시행 {Math.Max(1,mission.SurvivalPairNumber)} / {mission.SurvivalPairCount}  ·  "
                : "";
            survivalReadout.text = $"{progressPrefix}라운드 {Math.Max(1,mission.SurvivalRoundNumber)} / {mission.SurvivalRoundCount}   ·   {mission.SurvivalSeconds:F1}초\n"
                + $"처치 {mission.SurvivalKills}";
            RefreshSurvivalHealth(mission);
            survivalAmmo.text = $"{mission.Ammo:D2}  /  {mission.SurvivalMagazine:D2}";
            survivalAmmo.EnableInClassList("ammo-low", mission.Ammo <= Mathf.CeilToInt(mission.SurvivalMagazine * .2f));
            string reserve = mission.SurvivalReserve < 0 ? "예비 무제한" : $"예비 {mission.SurvivalReserve}";
            survivalAmmoStatus.text = (mission.IsReloading ? "재장전 중…" : "R  재장전") + "  ·  " + reserve;
            survivalReloadBar.style.display = mission.IsReloading ? DisplayStyle.Flex : DisplayStyle.None;
            survivalReloadBar.style.width = Length.Percent(mission.SurvivalReloadProgress*100);
            bool atMenu = mission.IsPaused;
            survivalMenu.style.display = atMenu ? DisplayStyle.Flex : DisplayStyle.None;
            if (atMenu)
            {
                bool between = mission.SurvivalBetweenRounds;
                survivalTitle.text = !between ? "게임 일시정지" : mission.SurvivalRoundNumber == 0 ? "라운드 준비" :
                    mission.CanStartSurvivalRound ? "라운드 결과" : "게임 세션 종료";
                survivalDetail.text = string.IsNullOrEmpty(mission.SurvivalResult) ? "준비되면 라운드를 시작하세요." : mission.SurvivalResult;
                survivalNext.style.display = !between || mission.CanStartSurvivalRound ? DisplayStyle.Flex : DisplayStyle.None;
                survivalNext.text = !between ? "계속" : mission.SurvivalRoundNumber == 0 ? "라운드 시작" : "다음 라운드";
            }
            return true;
        }
    }
}
