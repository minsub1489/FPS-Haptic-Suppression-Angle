using System;
using System.IO;
using System.Linq;
using UnityEngine;
using GCCD.Dts.Recognition;

namespace GCCD.Dts
{
    public sealed partial class ExperimentPlatform
    {
        public static StudyConfig MainStudyDefaults() => new StudyConfig {
            experiment_mode = "main_study", order_strategy = "random_per_session", sound_policy = "preserve_existing_fps", angles_are_example_only = false,
            position_error_mode = "horizontal_xz", device_required_for_real_session = false, simulation_mode = false,
            catch_trials_per_angle = 0, inter_trial_interval_seconds = 0, transition_seconds = 0, initial_countdown_seconds = 0,
            break_after_block = 0, break_duration_seconds = 0, haptic_duration_ms = MissionHapticEncoding.DurationMilliseconds
        };
        public bool StartMainExperiment(StudyConfig settings)
        {
            if (Phase != TrialPhase.Setup || GetComponent<MissionDemo>()) return false;
            try
            {
                var c = settings.Copy();
                c.catch_trials_per_angle = 0; c.inter_trial_interval_seconds = c.transition_seconds = c.initial_countdown_seconds = c.break_duration_seconds = 0; c.break_after_block = 0;
                var problems = c.Problems();
                if (problems.Length > 0) throw new ArgumentException(string.Join("\n", problems));
                ConnectEasy();
                if(c.enable_haptics&&!c.simulation_mode&&!ConnectionReady)throw new InvalidOperationException("조끼 연결을 확인하세요. 조끼 없이 진행하려면 진동 사용을 끄세요.");
                Participant = c.participant_id;
                SetMissionDuration(c.haptic_duration_ms);
                StartMission((int)c.angles_deg[0], c.minimum_threats_per_event, c.maximum_threats_per_event, c.direction_tolerance_deg, c.position_tolerance_m);
                GetComponent<MissionDemo>().ConfigureMainStudy(c); Error = ""; return true;
            }
            catch (Exception e) { Error = e.GetBaseException().Message; return false; }
        }
        internal bool MainDeviceConnected { get { return haptics.Ready(config, out _); } }
        internal bool MainPlayerOutputActive=>haptics.PlayerOutputActive;
    }

    public sealed partial class MissionDemo
    {
        StudyConfig mainSettings; StudySession mainSession; StudyFileLog mainLog; MainEnvironment mainEnvironment;
        int mainBlock, mainOriginalMask, mainAnnouncedBlock; bool mainExitRequested, mainFinished, mainDisposed, mainQuitDelivered;
        double mainAngleNoticeUntil;
        public string MainAngleNoticeText { get; private set; } = "";
        public int MainAngleChangeCount { get; private set; }
        public bool MainAngleNoticeVisible => IsMainExperiment && !IsComplete && RealNow < mainAngleNoticeUntil;
        string mainResponseToken = ""; int mainAppliedCompleted;
        public Action MainExitOverride;
        public bool IsMainExperiment => mainSettings != null;
        public bool IsResearchSession => IsMainExperiment && !mainSettings.simulation_mode;
        public int MainTotalTrials => IsMainExperiment ? mainSettings.angles_deg.Length*(mainSettings.threat_trials_per_angle+mainSettings.catch_trials_per_angle) : 0;
        public StudySession MainSession => mainSession;
        public string MainLogFolder => string.IsNullOrEmpty(folder) ? "" : Path.Combine(folder, "study");
        public bool MainFault => IsMainExperiment && (mainSession?.State == StudyState.Fault || mainFinished && !ExportsReady);
        internal static string MainDataRoot => Path.Combine(Application.persistentDataPath, "ExperimentData", "MAIN_EXPERIMENT");
        internal void ConfigureMainStudy(StudyConfig config) { mainSettings = config.Copy(); Physical = Physical && config.enable_haptics && !config.simulation_mode; }
        void BeginMainStudy()
        {
            if (!IsMainExperiment) return;
            Physical=mainSettings.enable_haptics&&!mainSettings.simulation_mode;
            mainOriginalMask = cam.cullingMask;
            mainSettings.haptic_duration_ms = HapticDurationMs;
            mainSettings.intensity_low = Strengths.Far/100.0; mainSettings.intensity_high = Strengths.Near/100.0;
            mainSettings.haptic_profile_json = JsonUtility.ToJson(Owner.MissionX40Profile());
            mainSettings.haptic_output_mode = Physical ? "vest_request_unconfirmed" : "no_vest";
            mainSettings.haptic_transport = Physical ? "local-player-v1" : "none";
            mainSettings.verified_device_name = Physical ? Owner.config.VerifiedDeviceName : "";
            mainSettings.device_required_for_real_session = Physical;
            string counterRoot = string.IsNullOrEmpty(Owner.DataRootOverride) ? MainDataRoot : Owner.DataRootOverride;
            Directory.CreateDirectory(counterRoot); string counter = Path.Combine(counterRoot, ".order-" + SessionStore.Hash(string.Join(",", mainSettings.angles_deg)).Substring(0,16));
            int allocation;
            using (new FileStream(counter+".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                allocation = File.Exists(counter) ? int.Parse(File.ReadAllText(counter)) : 0;
                SessionStore.AtomicWrite(counter, checked(allocation+1).ToString());
            }
            var plan = StudyPlanner.Build(mainSettings, allocation%6, Guid.NewGuid().ToString("N")); plan.started_utc = DateTime.UtcNow.ToString("O"); plan.allocation_index = allocation;
            mainLog = new StudyFileLog(MainLogFolder, mainSettings, plan, o => JsonUtility.ToJson(o), s => JsonUtility.FromJson<StudyAttempt>(s));
            mainEnvironment = new MainEnvironment(this);
            mainSession = new StudySession(mainSettings, plan, mainEnvironment, mainLog, () => RealNow*1000, () => mainExitRequested = true);
            mainSession.Start(); SyncMainState();
        }
        public void TickMainExperiment()
        {
            if (!IsMainExperiment || mainSession == null) return;
            mainSession.Tick(); SyncMainState();
            if (mainSession.State == StudyState.AwaitingResponse && WaitingForPlayer)
            {
                if (RealNow - responseStarted >= 2)
                {
                    mainSession.Pause("player_playback_unconfirmed");
                    SyncMainState();
                }
                else if (Owner.MainPlayerOutputActive)
                {
                    responseRecord.receipt.player_active_observed = true;
                    responseReadyAt = RealNow + HapticDurationMs / 1000.0;
                }
            }
            if (resumeRequested && mainSession.State == StudyState.Paused && RealNow >= nextReconnectPoll)
            {
                nextReconnectPoll = RealNow + .5;
                Owner.ConnectEasy();
                if (Owner.MainDeviceConnected) ResumeMainExperiment();
            }
        }
        void SyncMainState()
        {
            if (mainSession == null) return;
            if (locationResponse.Active && mainSession.State != StudyState.AwaitingResponse)
            {
                locationResponse.Complete();
                if (mainSession.CompletedCount > mainAppliedCompleted)
                {
                    // Pure experiment has no persistent combat targets between responses.
                }
                pendingSources = new Vector3[0]; mainAppliedCompleted = mainSession.CompletedCount;
            }
            if (mainSession.State == StudyState.InterTrial && mainAnnouncedBlock != mainSession.CurrentBlockIndex)
            {
                int next = mainSession.CurrentBlockIndex;
                if (mainAnnouncedBlock > 0) { MainAngleChangeCount++; MainAngleNoticeText = $"이전 각도 조건 완료 · 다음 각도 조건 {next}/{mainSettings.angles_deg.Length}을 진행합니다"; mainAngleNoticeUntil = RealNow + 2; }
                mainAnnouncedBlock = next;
                ResetMainBlock(next);
            }
            bool freeze = mainSession.State != StudyState.InterTrial;
            // Re-entering unpaused mode every frame postpones nextShot forever. Change pause only at a state boundary.
            if (paused != freeze) ApplyPause(freeze, freeze && !IsThreatResponse);
            cam.cullingMask = IsThreatResponse ? 0 : mainOriginalMask;
            if (mainSession.State == StudyState.Completed && !mainFinished)
            {
                mainFinished = true; FinishMission(false);
            }
            if (mainFinished && mainExitRequested && ExportsReady && !mainQuitDelivered) { mainQuitDelivered = true; QuitMainPlayer(); }
        }
        void QuitMainPlayer()
        {
            if (MainExitOverride != null) { MainExitOverride(); return; }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        bool CompleteMainResponse()
        {
            if (!ResponseReady || mainSession?.State != StudyState.AwaitingResponse || mainResponseToken != mainSession.ActiveAttemptId) return false;
            var response = StudyResponse.MapMarks(locationResponse.Markers);
            bool accepted = mainSession.Submit(mainResponseToken, response); SyncMainState(); return accepted;
        }
        public void PauseMainExperiment() { mainSession?.Pause("participant_pause"); SyncMainState(); }
        bool resumeRequested;
        double nextReconnectPoll;
        public string PauseMessage => resumeRequested ? "조끼 재연결 대기 중" : mainSession?.Error;
        public void ResumeMainExperiment()
        {
            if (mainSession?.State != StudyState.Paused) return;
            if (Physical && !Owner.MainDeviceConnected)
            {
                resumeRequested = true;
                Owner.ConnectEasy();
                return;
            }
            resumeRequested = false;
            mainSession.Resume();
            SyncMainState();
        }
        void AbortMainExperiment()
        {
            if (mainSession == null) return;
            mainSession.Abort(); SyncMainState();
        }
        void DisposeMainStudy()
        {
            if (!IsMainExperiment || mainDisposed) return;
            mainDisposed = true; mainSession?.Abort(); mainLog?.Dispose();
            if (cam) cam.cullingMask = mainOriginalMask;
        }
        void ResetMainBlock(int block)
        {
            if (mainBlock == block) return;
            mainBlock = block;
            foreach (var pair in shootable) { if (pair.Key) pair.Key.enabled = false; if (pair.Value) Destroy(pair.Value); }
            shootable.Clear();
            if (body) body.enabled = false;
            yaw = pitch = vertical = recoil = 0; crouched = false; ammo = 30; reloadUntil = 0;
            transform.SetPositionAndRotation(ArenaCenter, Quaternion.identity);
            if (body) { body.height = StandingHeight; body.center = new Vector3(0,-.8f,0); body.enabled = true; }
            Physics.SyncTransforms();
        }
        sealed class MainEnvironment : IStudyEnvironment, IStudyContext, IStudyCommitObserver
        {
            readonly MissionDemo m;
            public MainEnvironment(MissionDemo mission) { m = mission; }
            public bool DeviceConnected => m.Physical && m.Owner.MainDeviceConnected;
            public bool IsDeviceReady => !m.Physical || DeviceConnected;
            public double ObserverX => m.transform.position.x;
            public double ObserverY => m.transform.position.y;
            public double ObserverZ => m.transform.position.z;
            public double ObserverYaw => m.yaw;
            public void StopAllFeedback() { m.Owner.StopMissionHaptics(); }
            public void Reset() { m.mainBlock = 0; m.ResetMainBlock(m.mainSession.CurrentTrial.block_index); }
            public StudyThreat[] Emit(PlannedStudyTrial trial, double angle)
            {
                m.SuppressionTheta = (int)angle;
                var locations = trial.is_catch ? new MissionSpawnPoint[0] : MissionSpawnPlanner.Plan(trial.scenario_seed, trial.threats.Length, ObserverX, ObserverZ, ObserverYaw, true, (x,z)=>false, true, excludeSideGaps:true);
                var actual = locations.Select(p => { var at = new Vector3((float)p.X,1.9f,(float)p.Z); var d = at-m.transform.position; return new { At=at, Distance=d.magnitude, Bearing=Angles.Bearing(d.x,d.z,ObserverYaw) }; }).ToArray();
                var threats = actual.Select((p,i)=>new Threat("E"+(i+1),true,true,true,p.At.x,p.At.y,p.At.z,p.Distance,p.Bearing)).ToArray();
                var policy = ThreatPolicy.ApplyAngle(threats, angle);
                var retained = new System.Collections.Generic.HashSet<string>(policy.Kept.Select(t=>t.Id));
                var receipt = m.Physical && !trial.is_catch ? m.Owner.MissionPulse(policy.Kept, true, m.Strengths, m.HapticDurationMs) : new OutputReceipt { status = m.Physical ? "CATCH_NO_OUTPUT" : "NO_VEST", submitted = false, simulated = false, utc = DateTime.UtcNow.ToString("O") };
                m.mainResponseToken = m.mainSession.ActiveAttemptId;
                if (m.Physical && !trial.is_catch && !receipt.submitted) throw new InvalidOperationException("haptic_output_failed");
                if (!m.BeginThreatResponse(threats, receipt, threats.Select(t=>!retained.Contains(t.Id)).ToArray())) throw new IOException("mission_response_snapshot_save_failed");
                m.ThreatEventsOccurred++;
                return threats.Select(t=>new StudyThreat {
                    threat_id=t.Id,position_x_m=t.X,position_y_m=t.Y,position_z_m=t.Z,distance_m=t.Distance,bearing_deg=t.Bearing,
                    feedback_requested=true,feedback_suppressed=!retained.Contains(t.Id),suppression_reason=retained.Contains(t.Id)?"not_applicable":"angle_filter",
                    haptic_intensity=m.Physical&&retained.Contains(t.Id)?m.Strengths.AtDistance(t.Distance)/100:0,
                    haptic_duration_ms=m.Physical&&retained.Contains(t.Id)?m.HapticDurationMs:0,
                    haptic_command_utc=m.Physical&&retained.Contains(t.Id)?receipt.utc:"",haptic_output_status=receipt.status,
                    haptic_command_monotonic_ms=receipt.submit_started*1000,haptic_submit_returned_monotonic_ms=receipt.submit_returned*1000,
                    requested_motor_array=m.Physical&&retained.Contains(t.Id)?MissionHapticEncoding.Compose(new[]{t},m.Owner.MissionX40Profile(),m.transform.position.y,m.Strengths):new int[40]
                }).ToArray();
            }
            public void BeforeCommit(StudyAttempt attempt)
            {
                if (m.responseRecord == null || m.responseRecord.attempt_id != attempt.attempt_id) return;
                m.responseRecord.state=attempt.response_status;
                m.responseRecord.response_seconds=attempt.has_response?attempt.reaction_time_ms/1000:-1;
                m.responseRecord.draft_response_positions=m.locationResponse.Markers.Select(p=>new Vector3((float)p.X,0,(float)p.Z)).ToArray();
                m.responseRecord.response_positions=attempt.response_status=="completed"?m.responseRecord.draft_response_positions:new Vector3[0];
                m.responseRecord.invalid_reason=attempt.invalid_reason;
                if (!m.WriteResponse()) throw new IOException("mission_response_commit_failed");
            }
        }
    }
}
