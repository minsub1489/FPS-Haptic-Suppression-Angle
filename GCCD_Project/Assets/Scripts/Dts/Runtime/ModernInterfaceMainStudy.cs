using UnityEngine;
using UnityEngine.UIElements;
namespace GCCD.Dts
{
    public sealed partial class ModernInterface
    {
        VisualElement mainAngleNotice; Label mainAngleNoticeTitle;
        void BuildMainStudyView()
        {
            mainAngleNotice = new VisualElement { name = "mainAngleNotice", pickingMode = PickingMode.Ignore };
            mainAngleNotice.style.position = Position.Absolute; mainAngleNotice.style.left = Length.Percent(30); mainAngleNotice.style.top = 88; mainAngleNotice.style.width = Length.Percent(40);
            mainAngleNotice.style.backgroundColor = new Color(.025f,.06f,.07f,.94f);
            mainAngleNotice.style.paddingLeft = mainAngleNotice.style.paddingRight = 16;
            mainAngleNotice.style.paddingTop = mainAngleNotice.style.paddingBottom = 12;
            mainAngleNoticeTitle = new Label { pickingMode = PickingMode.Ignore };
            mainAngleNoticeTitle.style.fontSize = 21; mainAngleNoticeTitle.style.color = Color.white; mainAngleNoticeTitle.style.whiteSpace = WhiteSpace.Normal; mainAngleNoticeTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            mainAngleNotice.Add(mainAngleNoticeTitle); mainAngleNotice.style.display = DisplayStyle.None; root.Add(mainAngleNotice);
        }
        void RefreshMainStudy(MissionDemo mission)
        {
            bool active = mission && mission.IsMainExperiment;
            mainAngleNotice.style.display = active && mission.MainAngleNoticeVisible ? DisplayStyle.Flex : DisplayStyle.None;
            if (active) mainAngleNoticeTitle.text = mission.MainAngleNoticeText;
            if (active && mission.MainSession?.State == GCCD.Dts.Recognition.StudyState.AwaitingResponse) pause.style.display = DisplayStyle.None;
            if (active && (mission.MainFault || mission.MainSession?.State == GCCD.Dts.Recognition.StudyState.Paused) && !mission.IsComplete && !mission.IsThreatResponse)
            {
                pause.style.display = DisplayStyle.Flex;
                pauseTitle.text = mission.MainFault ? "저장·장치 확인이 필요합니다" : string.IsNullOrEmpty(mission.PauseMessage) ? "본 실험 일시정지" : mission.PauseMessage;
                continueButton.SetEnabled(!mission.MainFault);
            }
            else continueButton.SetEnabled(true);
        }
    }
}
