using System;
using System.Linq;
using System.Collections.Generic;

namespace GCCD.Dts.Recognition
{
    [Serializable]
    public sealed class StudyConfig
    {
        public string schema_version = "1.0.0", experiment_mode = "recognition_A", participant_id = "P001";
        public double[] angles_deg = { 0, 15, 30, 45, 60, 90 };
        public bool angles_are_example_only = true;
        public int threat_trials_per_angle = 12, catch_trials_per_angle = 2, random_seed = 123456;
        public double response_timeout_seconds = 5, inter_trial_interval_seconds = 1, transition_seconds = 2, initial_countdown_seconds = 3;
        public int break_after_block = 3;
        public double break_duration_seconds = 60;
        public bool auto_exit_after_flush = true, blind_participant = true, device_required_for_real_session = true, simulation_mode;
        public string order_strategy = "balanced_latin_square", sound_policy = "preserve_existing_experiment_A";
        public double direction_tolerance_deg = 15, position_tolerance_m = 3;
        public string position_error_mode = "project_current_behavior_confirm_before_study";
        public string suppression_algorithm = "preserve_existing_implementation", event_count_unit = "threat_trial_not_individual_enemy", notes = "";
        public int haptic_duration_ms = 500;
        public double intensity_low = .15, intensity_high = .75;
        public string haptic_profile_json = "", haptic_transport = "", verified_device_name = "";
        public int minimum_threats_per_event = 2, maximum_threats_per_event = 7;
        public string haptic_output_mode = "unspecified";
        public bool enable_haptics = true;
        public StudyConfig Copy() { var c = (StudyConfig)MemberwiseClone(); c.angles_deg = angles_deg == null ? null : (double[])angles_deg.Clone(); return c; }
        public string[] Problems()
        {
            var p = new List<string>();
            try { SessionStore.ValidateId(participant_id); } catch (ArgumentException) { p.Add("익명 참가자 ID를 1~32자 문자·숫자·_-로 입력하세요."); }
            bool main = experiment_mode == "main_study";
            if (schema_version != "1.0.0" || (!main && experiment_mode != "recognition_A")) p.Add("지원하지 않는 설정 버전/실험입니다.");
            if (main && (minimum_threats_per_event < 1 || maximum_threats_per_event < minimum_threats_per_event || maximum_threats_per_event > MissionSpawnPlanner.MaximumThreatCount)) p.Add("위협 수 범위를 확인하세요.");
            if (main && angles_deg != null && angles_deg.Any(a => a != Math.Truncate(a))) p.Add("억제각 6개를 정수로 입력하세요.");
            bool selectable = main && order_strategy == "random_per_session";
            if (angles_deg == null || (selectable ? angles_deg.Length < 1 || angles_deg.Length > 6 : angles_deg.Length != 6) || angles_deg.Any(a => !Finite(a) || a < 0 || a > 180) || angles_deg.Distinct().Count() != angles_deg.Length) p.Add(selectable ? "진행할 각도를 하나 이상 선택하세요." : "서로 다른 각도 6개를 입력하세요.");
            if (threat_trials_per_angle < 1 || threat_trials_per_angle > 1000 || catch_trials_per_angle < 0 || catch_trials_per_angle > 1000) p.Add("N은 1~1000, C는 0~1000 범위입니다.");
            if (!Finite(response_timeout_seconds) || response_timeout_seconds <= 0 || response_timeout_seconds > 600) p.Add("응답 제한은 0초 초과 600초 이하입니다.");
            if (new[] { inter_trial_interval_seconds, transition_seconds, initial_countdown_seconds, break_duration_seconds }.Any(t => !Finite(t) || t < 0 || t > 3600)) p.Add("전환·대기·휴식 시간을 0~3600초로 입력하세요.");
            if (break_after_block < 0 || break_after_block > 5) p.Add("휴식 위치는 0(없음) 또는 1~5입니다.");
            if (!Finite(direction_tolerance_deg) || direction_tolerance_deg < 0 || direction_tolerance_deg > 180 || !Finite(position_tolerance_m) || position_tolerance_m < 0) p.Add("방향·위치 허용 오차를 확인하세요.");
            if (!blind_participant || (order_strategy != "balanced_latin_square" && !(main && order_strategy == "random_per_session")) || sound_policy != (main ? "preserve_existing_fps" : "preserve_existing_experiment_A") || suppression_algorithm != "preserve_existing_implementation" || event_count_unit != "threat_trial_not_individual_enemy") p.Add("순서·음향·억제·이벤트 단위 설정을 확인하세요.");
            if (!main && !simulation_mode && (angles_are_example_only || !device_required_for_real_session || position_error_mode != "horizontal_xz")) p.Add("실측 전 각도 확정과 horizontal_xz 위치 판정, 장치 필수를 확인하세요.");
            if (position_error_mode != "horizontal_xz" && position_error_mode != "project_current_behavior_confirm_before_study") p.Add("현재 구현은 horizontal_xz 위치 오차를 사용합니다.");
            if (haptic_duration_ms < 100 || haptic_duration_ms > 5000 || (!main && haptic_duration_ms >= response_timeout_seconds * 1000)) p.Add(main ? "진동 시간은 0.1~5초로 입력하세요." : "진동 지속시간은 100~5000ms이며 응답 제한보다 짧아야 합니다.");
            if (!Finite(intensity_low) || !Finite(intensity_high) || intensity_low <= 0 || intensity_high > 1 || (main ? intensity_low > intensity_high : intensity_low >= intensity_high)) p.Add("진동 세기는 0 < Low < High ≤ 1이어야 합니다.");
            return p.ToArray();
        }
        static bool Finite(double x) { return !double.IsNaN(x) && !double.IsInfinity(x); }
    }

    public enum StudyState { Setup, Transition, Countdown, AwaitingResponse, InterTrial, Break, Paused, Completed, Fault, Aborted }
    [Serializable] public sealed class PlannedStudyTrial
    {
        public string trial_id, scenario_id, expected_priority_threat_id;
        public int block_index, trial_index, scenario_seed;
        public bool is_catch;
        public StudyThreat[] threats;
        public PlannedStudyTrial Copy() { var t = (PlannedStudyTrial)MemberwiseClone(); t.threats = threats.Select(x => x.Copy()).ToArray(); return t; }
    }
    [Serializable] public sealed class StudyPlan
    {
        public const string EqualThreatMainVersion = "pure-main-study-v6";
        public const string AlgorithmVersion = "distance-id-inclusive-half-angle-v1";
        public string session_id, started_utc, scenario_bank_version = "stratified-static-banks-v1", experiment_version = "recognition-a-automation-v1";
        public int order_row, session_seed, allocation_index;
        public double[] assigned_order;
        public PlannedStudyTrial[] trials;
        public StudyPlan Copy() { var p = (StudyPlan)MemberwiseClone(); p.assigned_order = (double[])assigned_order.Clone(); p.trials = trials.Select(t => t.Copy()).ToArray(); return p; }
    }
    [Serializable] public sealed class StudyThreat
    {
        public string threat_id, enemy_type = "static_simultaneous", suppression_reason = "not_applicable", haptic_command_utc = "";
        public bool is_priority, occluded, feedback_requested, feedback_suppressed;
        public double position_x_m, position_y_m, position_z_m, distance_m, bearing_deg, priority_score, haptic_intensity, haptic_command_monotonic_ms;
        public int haptic_duration_ms;
        public string haptic_output_status = "not_requested";
        public double haptic_submit_returned_monotonic_ms;
        public int[] requested_motor_array = new int[0];
        public Threat ToThreat() { return new Threat(threat_id, true, Angles.IsOffscreen(bearing_deg, 90), true, position_x_m, position_y_m, position_z_m, distance_m, bearing_deg); }
        public StudyThreat Copy() { var t = (StudyThreat)MemberwiseClone(); t.requested_motor_array = requested_motor_array == null ? new int[0] : (int[])requested_motor_array.Clone(); return t; }
    }
    [Serializable] public sealed class StudyAttempt
    {
        public string participant_id, session_id, trial_id, attempt_id, trial_type, scenario_id, ground_truth_threat_id = "";
        public int block_index, trial_index, scenario_seed, threat_count, suppressed_count, session_seed;
        public double suppression_angle_deg, ground_truth_direction_deg, ground_truth_x_m, ground_truth_y_m, ground_truth_z_m;
        public bool has_ground_truth, priority_threat_suppressed, device_ready;
        public string trial_started_utc, response_status = "", commit_utc = "", invalid_reason = "", algorithm_version = StudyPlan.AlgorithmVersion;
        public double trial_start_monotonic_ms, response_direction_deg, response_x_m, response_y_m, response_z_m, response_monotonic_ms, reaction_time_ms, direction_error_deg, position_error_m;
        public double observer_x_m, observer_y_m, observer_z_m, observer_yaw_deg;
        public bool has_response, response_detected, direction_correct, position_correct, joint_correct, valid_for_primary_analysis;
        public int presence_tp, presence_fp, presence_fn, presence_tn;
        public StudyThreat[] threats = new StudyThreat[0];
        public MissionSpawnPoint[] response_marks = new MissionSpawnPoint[0];
        public StudyAttempt Copy()
        {
            var a = (StudyAttempt)MemberwiseClone();
            a.threats = threats.Select(t => t.Copy()).ToArray();
            a.response_marks = response_marks == null ? new MissionSpawnPoint[0] : (MissionSpawnPoint[])response_marks.Clone();
            return a;
        }
    }
    public sealed class StudyResponse
    {
        public bool Detected; public double X, Y, Z;
        public MissionSpawnPoint[] Marks { get; private set; }
        public static StudyResponse MapMarks(MissionSpawnPoint[] marks)
        {
            foreach (var mark in marks) { Angles.Finite(mark.X); Angles.Finite(mark.Z); }
            return new StudyResponse { Detected = marks.Length > 0, Marks = (MissionSpawnPoint[])marks.Clone() };
        }
        public static StudyResponse NoThreat() { return new StudyResponse(); }
        public static StudyResponse Position(double x, double y, double z) { Angles.Finite(x); Angles.Finite(y); Angles.Finite(z); return new StudyResponse { Detected = true, X = x, Y = y, Z = z }; }
    }
    public interface IStudyEnvironment
    {
        bool IsDeviceReady { get; }
        void Reset();
        StudyThreat[] Emit(PlannedStudyTrial trial, double angle);
        void StopAllFeedback();
    }
    public interface IStudyLog : IDisposable
    {
        void SaveSession(StudyState state, int completed);
        void Event(string state, string code, string trial, string attempt, string message);
        void Begin(StudyAttempt result);
        void Commit(StudyAttempt result);
        void Flush();
    }
    public interface IStudyContext
    {
        bool DeviceConnected { get; }
        double ObserverX { get; } double ObserverY { get; } double ObserverZ { get; } double ObserverYaw { get; }
    }
    public interface IStudyCommitObserver { void BeforeCommit(StudyAttempt attempt); }
}
