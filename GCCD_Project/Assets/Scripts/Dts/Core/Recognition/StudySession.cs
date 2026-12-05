using System;
using System.Linq;
using System.IO;

namespace GCCD.Dts.Recognition
{
    // All entry points run on Unity's main thread. The terminal guard also rejects stale UI callbacks.
    public sealed class StudySession
    {
        readonly StudyConfig config; readonly StudyPlan plan; readonly IStudyEnvironment environment; readonly IStudyLog log;
        readonly Func<double> clock; readonly Action exit;
        StudyAttempt active; bool finalized, closed, exitRequested;
        double deadline, pausedRemaining; StudyState pausedState;
        public StudyState State { get; private set; } = StudyState.Setup;
        public int CompletedCount { get; private set; }
        public int CurrentBlockIndex => CompletedCount < plan.trials.Length ? plan.trials[CompletedCount].block_index : plan.assigned_order.Length;
        bool FastMain => config.experiment_mode == "main_study";
        bool EqualThreats => plan.experiment_version == StudyPlan.EqualThreatMainVersion;
        public string Error { get; private set; } = "";
        public string ActiveAttemptId { get { return active == null ? "" : active.attempt_id; } }
        public PlannedStudyTrial CurrentTrial { get { return CompletedCount < plan.trials.Length ? plan.trials[CompletedCount].Copy() : null; } }
        public double RemainingSeconds { get { return Math.Max(0, deadline - clock()) / 1000; } }
        public bool IsTerminal { get { return State == StudyState.Completed || State == StudyState.Aborted || State == StudyState.Fault; } }
        public StudySession(StudyConfig config, StudyPlan plan, IStudyEnvironment environment, IStudyLog log, Func<double> clockMilliseconds, Action exit, int alreadyCommitted = 0)
        {
            if (config.Problems().Length != 0) throw new ArgumentException(string.Join("\n", config.Problems()));
            if (alreadyCommitted < 0 || alreadyCommitted > plan.trials.Length) throw new ArgumentException("Invalid recovery cursor.");
            StudyPlanner.Validate(config, plan);
            this.config = config.Copy(); this.plan = plan.Copy(); this.environment = environment; this.log = log; clock = clockMilliseconds; this.exit = exit;
            CompletedCount = alreadyCommitted;
        }
        public void Start()
        {
            if (State != StudyState.Setup) return;
            Guard(() => { if (CompletedCount == plan.trials.Length) Finish(); else if (FastMain) ScheduleMainThreat(); else Enter(StudyState.Transition, config.transition_seconds); });
        }
        public void Tick()
        {
            if (IsTerminal || State == StudyState.Setup || State == StudyState.Paused) return;
            Guard(() =>
            {
                if (!environment.IsDeviceReady) { PauseInternal("device_disconnected"); return; }
                if (clock() < deadline) return;
                switch (State)
                {
                    case StudyState.Transition: Enter(StudyState.Countdown, config.initial_countdown_seconds); break;
                    case StudyState.Countdown: BeginTrial(); break;
                    case StudyState.AwaitingResponse: FinalizeAttempt("timeout", null, true, ""); break;
                    case StudyState.InterTrial:
                        if (FastMain) BeginTrial();
                        else if (CompletedCount == plan.trials.Length) Finish();
                        else if (CurrentTrial.block_index != plan.trials[CompletedCount - 1].block_index)
                        {
                            bool rest = config.break_after_block == plan.trials[CompletedCount - 1].block_index && config.break_duration_seconds > 0;
                            Enter(rest ? StudyState.Break : StudyState.Transition, rest ? config.break_duration_seconds : config.transition_seconds);
                        }
                        else Enter(StudyState.Transition, config.transition_seconds);
                        break;
                    case StudyState.Break: Enter(StudyState.Transition, config.transition_seconds); break;
                }
            });
        }
        void ScheduleMainThreat()
        {
            var trial = CurrentTrial;
            double seconds = StudyPlanner.MainThreatDelaySeconds(trial);
            Enter(StudyState.InterTrial, seconds);
            log.Event(State.ToString(), "threat_scheduled", trial.trial_id, "", seconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
        }
        void BeginTrial()
        {
            var t = CurrentTrial;
            environment.StopAllFeedback(); environment.Reset();
            active = new StudyAttempt { participant_id = config.participant_id, session_id = plan.session_id, trial_id = t.trial_id, attempt_id = Guid.NewGuid().ToString("N"), trial_type = t.is_catch ? "catch" : "threat", block_index = t.block_index, trial_index = t.trial_index, scenario_id = t.scenario_id, scenario_seed = t.scenario_seed, session_seed = config.random_seed, suppression_angle_deg = plan.assigned_order[t.block_index - 1], device_ready = environment.IsDeviceReady };
            if (environment is IStudyContext context) { active.device_ready = context.DeviceConnected; active.observer_x_m = context.ObserverX; active.observer_y_m = context.ObserverY; active.observer_z_m = context.ObserverZ; active.observer_yaw_deg = context.ObserverYaw; }
            finalized = false;
            SetSnapshot(t.threats.Select(x => x.Copy()).ToArray());
            log.Begin(active); // A process crash before a terminal commit is recoverable as an invalid attempt.
            log.Event(State.ToString(), "attempt_started", active.trial_id, active.attempt_id, "");
            // Event onset is the frozen threat snapshot immediately before the synchronous haptic request.
            active.trial_start_monotonic_ms = clock(); active.trial_started_utc = DateTime.UtcNow.ToString("O");
            try
            {
                if (!environment.IsDeviceReady) throw new InvalidOperationException("device_not_ready");
                var emitted = environment.Emit(t, active.suppression_angle_deg);
                if (emitted == null || emitted.Length != t.threats.Length || emitted.Any(x => x == null) || emitted.Select(x => x.threat_id).Distinct().Count() != emitted.Length) throw new InvalidOperationException("invalid_spawn_snapshot");
                SetSnapshot(emitted);
                if (!EqualThreats)
                {
                    var priority = emitted.Where(x => x.is_priority).ToArray();
                    if (priority.Length != (t.is_catch ? 0 : 1) || (!t.is_catch && priority[0].threat_id != t.expected_priority_threat_id))
                        throw new InvalidOperationException("priority_snapshot_mismatch");
                }
                log.Begin(active);
                Enter(StudyState.AwaitingResponse, FastMain ? double.PositiveInfinity : config.response_timeout_seconds);
                // Main experiment stays open until explicit submission; legacy sessions retain their timed response budget.
                deadline = FastMain ? double.PositiveInfinity : active.trial_start_monotonic_ms + config.response_timeout_seconds * 1000;
            }
            catch (Exception e)
            {
                if (e is IOException || e is UnauthorizedAccessException) throw;
                FinalizeAttempt("invalid", null, false, "spawn_or_output_failure");
                pausedState = FastMain ? StudyState.InterTrial : StudyState.Transition;
                pausedRemaining = (FastMain ? StudyPlanner.MainThreatDelaySeconds(CurrentTrial) : config.transition_seconds) * 1000;
                Error = "장치 또는 위협 생성 확인이 필요합니다."; Enter(StudyState.Paused, 0);
            }
        }
        void SetSnapshot(StudyThreat[] threats)
        {
            active.threats = threats; active.threat_count = threats.Length; active.suppressed_count = threats.Count(x => x.feedback_suppressed);
            if (EqualThreats)
            {
                active.has_ground_truth = threats.Length != 0;
                return;
            }
            var p = threats.FirstOrDefault(x => x.is_priority);
            if (p == null) return;
            active.has_ground_truth = true; active.ground_truth_threat_id = p.threat_id; active.ground_truth_direction_deg = p.bearing_deg;
            active.ground_truth_x_m = p.position_x_m; active.ground_truth_y_m = p.position_y_m; active.ground_truth_z_m = p.position_z_m; active.priority_threat_suppressed = p.feedback_suppressed;
        }
        public bool Submit(string attemptId, StudyResponse response)
        {
            if (State != StudyState.AwaitingResponse || active == null || finalized || attemptId != active.attempt_id || response == null) return false;
            if (clock() >= deadline) { Tick(); return false; }
            if (EqualThreats != (response.Marks != null)) return false;
            if (!EqualThreats && response.Detected)
            {
                if (response.X == active.observer_x_m && response.Z == active.observer_z_m) return false;
                try { StudyResponse.Position(response.X, response.Y, response.Z); } catch (ArgumentException) { return false; }
            }
            Guard(() => { if (!environment.IsDeviceReady) PauseInternal("device_disconnected"); else FinalizeAttempt("completed", response, true, ""); });
            return State != StudyState.Paused && State != StudyState.Fault;
        }
        void FinalizeAttempt(string status, StudyResponse response, bool valid, string reason)
        {
            if (active == null || finalized) return;
            finalized = true; environment.StopAllFeedback();
            active.response_status = status; active.valid_for_primary_analysis = valid; active.invalid_reason = reason;
            StudyScoring.Score(active, response, clock(), config); active.commit_utc = DateTime.UtcNow.ToString("O");
            if (environment is IStudyCommitObserver observer) observer.BeforeCommit(active);
            log.Commit(active); // ACK includes durable threat rows, trial row and flush. No count before this point.
            active = null;
            if (valid)
            {
                CompletedCount++;
                if (CompletedCount == plan.trials.Length) Finish();
                else if (FastMain) ScheduleMainThreat();
                else Enter(StudyState.InterTrial, config.inter_trial_interval_seconds);
            }
        }
        public void Pause(string code) { if (!IsTerminal && State != StudyState.Setup && State != StudyState.Paused) Guard(() => PauseInternal(code)); }
        void PauseInternal(string code)
        {
            if (code == "player_playback_unconfirmed") Error = "조끼 재생 확인 실패 · 실험 계속을 눌러 같은 시행을 다시 시작하세요.";
            if (code == "device_disconnected") Error = "조끼 연결 끊김 · 재연결 후 실험 계속을 누르세요.";
            pausedState = State; pausedRemaining = Math.Max(0, deadline - clock());
            environment.StopAllFeedback();
            if (active != null) { FinalizeAttempt("invalid", null, false, code); pausedState = FastMain ? StudyState.InterTrial : StudyState.Transition; pausedRemaining = (FastMain ? StudyPlanner.MainThreatDelaySeconds(CurrentTrial) : config.transition_seconds) * 1000; }
            log.Event(State.ToString(), "pause", CurrentTrial?.trial_id ?? "", "", code);
            Enter(StudyState.Paused, 0);
        }
        public void Resume()
        {
            if (State != StudyState.Paused) return;
            Guard(() => { if (!environment.IsDeviceReady) { Error = "장치 연결을 확인하세요."; return; } Error = ""; Enter(pausedState == StudyState.Setup ? StudyState.Transition : pausedState, pausedRemaining / 1000); });
        }
        public void Abort()
        {
            if (IsTerminal) return;
            Guard(() => { environment.StopAllFeedback(); if (active != null) FinalizeAttempt("aborted", null, false, "participant_abort"); Enter(StudyState.Aborted, 0); Close(); });
        }
        void Enter(StudyState state, double seconds)
        {
            State = state; deadline = clock() + seconds * 1000;
            log.Event(state.ToString(), "state_changed", CurrentTrial?.trial_id ?? "", ActiveAttemptId, "");
            log.SaveSession(state, CompletedCount);
        }
        void Finish()
        {
            environment.StopAllFeedback();
            log.Flush(); Enter(StudyState.Completed, 0); log.Flush(); Close();
            if (config.auto_exit_after_flush && !exitRequested) { exitRequested = true; exit?.Invoke(); }
        }
        void Close() { if (!closed) { log.Flush(); log.Dispose(); closed = true; } }
        void Guard(Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                try { environment.StopAllFeedback(); } catch { }
                State = StudyState.Fault; Error = e is IOException || e is UnauthorizedAccessException ? "저장 오류입니다. 데이터를 확인한 뒤 복구하세요." : "실험을 안전 중단했습니다. 관리자 확인이 필요합니다.";
                try { log.Event(State.ToString(), "fatal_error", CurrentTrial?.trial_id ?? "", ActiveAttemptId, e.GetType().Name); log.SaveSession(State, CompletedCount); } catch { /* Durable journal is retained; never count or exit on a failed save. */ }
            }
        }
    }
}
