using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;

namespace GCCD.Dts.Recognition
{
    [Serializable] public sealed class StudySnapshot
    {
        public string schema_version = "1.0.0", state, updated_utc, config_sha256, plan_sha256;
        public int completed_valid_trials;
        public bool simulation_mode;
        public string coordinate_system = "Unity world metres; observer=(0,1.7,0); +Z forward; +X right; yaw=0; bearing clockwise";
        public string event_onset = "frozen simultaneous threat snapshot immediately before synchronous haptic API request; physical onset unacknowledged";
        public string timing_policy = "configured_legacy_intervals";
        public string response_policy = "configured_timeout";
        public string position_error_policy = "horizontal_xz; inclusive thresholds; no X40 side-gap scoring compensation";
        public string priority_policy = "ascending distance then ordinal threat_id; priority_score=1/distance; independent of suppression";
        public string eligibility_policy = "all actual sources including on-screen; feedback_requested marks filter candidates; suppressed count includes angle_filter only";
        public string presence_policy = "position response=detected; no-threat/timeout=undetected; catch timeout=TN; missing metric denominators=NA; no catch => P/R/F1=NA";
        public string storage_policy = "checksummed per-attempt journal authoritative; CSV durable projections acknowledged before progress; recovery archives/rebuilds CSV from journal";
        public StudyConfig config; public StudyPlan plan;
    }
    [Serializable] sealed class StudySystemEvent
    {
        public string utc, state, trial_id, attempt_id, severity, code, message;
    }
    public sealed class StudyFileLog : IStudyLog
    {
        public const string TrialHeader = "participant_id,session_id,block_index,trial_index,trial_id,attempt_id,trial_type,scenario_id,scenario_seed,suppression_angle_deg,ground_truth_threat_id,ground_truth_direction_deg,ground_truth_x_m,ground_truth_y_m,ground_truth_z_m,threat_count,suppressed_count,priority_threat_suppressed,device_ready,trial_started_utc,trial_start_monotonic_ms,response_status,response_detected,response_direction_deg,response_x_m,response_y_m,response_z_m,response_monotonic_ms,reaction_time_ms,direction_error_deg,position_error_m,direction_correct,position_correct,joint_correct,presence_tp,presence_fp,presence_fn,presence_tn,algorithm_version,session_seed,commit_utc,valid_for_primary_analysis,invalid_reason";
        public const string ThreatHeader = "participant_id,session_id,block_index,trial_id,attempt_id,threat_id,is_priority,position_x_m,position_y_m,position_z_m,distance_m,bearing_deg,enemy_type,occluded,priority_score,feedback_requested,feedback_suppressed,suppression_reason,haptic_intensity,haptic_duration_ms,haptic_command_utc,algorithm_version";
        public const string SummaryHeader = "participant_id,session_id,block_index,suppression_angle_deg,planned_threat_trials,completed_threat_trials,planned_catch_trials,completed_catch_trials,valid_primary_trials,joint_accuracy,mean_direction_error_deg,mean_position_error_m,mean_reaction_time_ms,suppression_rate,critical_threat_miss_rate,precision,recall,f1,timeout_count,invalid_attempt_count";
        readonly string folder; readonly StudyConfig config; readonly StudyPlan plan; readonly Func<object, string> json;
        readonly FileStream sessionLock; readonly string configHash, planHash; bool disposed;
        readonly List<StudyAttempt> committed = new List<StudyAttempt>();
        public IReadOnlyList<StudyAttempt> Committed { get { return committed.Select(a => a.Copy()).ToArray(); } }
        public StudyFileLog(string folder, StudyConfig config, StudyPlan plan, Func<object, string> serialize, Func<string, StudyAttempt> deserialize, bool resume = false)
        {
            StudyPlanner.Validate(config, plan);
            this.folder = Path.GetFullPath(folder); this.config = config.Copy(); this.plan = plan.Copy(); json = serialize;
            configHash = SessionStore.Hash(json(this.config)); planHash = SessionStore.Hash(json(plan));
            if (!resume && Directory.Exists(this.folder)) throw new IOException("Session folder already exists.");
            if (resume && !Directory.Exists(this.folder)) throw new IOException("Session folder does not exist.");
            Directory.CreateDirectory(Path.Combine(this.folder, "journal"));
            try
            {
                sessionLock = new FileStream(Path.Combine(this.folder, ".session.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                if (resume)
                {
                    if (File.ReadAllText(Path.Combine(this.folder, "config.sha256")) != configHash || File.ReadAllText(Path.Combine(this.folder, "plan.sha256")) != planHash) throw new InvalidDataException("Recovery configuration/plan mismatch.");
                    foreach (var path in Directory.GetFiles(Path.Combine(this.folder, "journal"), "*.committed.json").OrderBy(p => p, StringComparer.Ordinal))
                    {
                        var a = deserialize(SessionStore.ReadCommitted(path));
                        ValidateRecoveredIdentity(a, path, ".committed.json");
                        if (a == null || a.session_id != plan.session_id || a.participant_id != config.participant_id || !plan.trials.Any(t => t.trial_id == a.trial_id)) throw new InvalidDataException("Invalid attempt identity.");
                        committed.Add(a);
                    }
                    if (committed.Select(a => a.attempt_id).Distinct().Count() != committed.Count || committed.Where(a => a.valid_for_primary_analysis).Select(a => a.trial_id).Distinct().Count() != committed.Count(a => a.valid_for_primary_analysis)) throw new InvalidDataException("Duplicate committed identity.");
                    foreach (var pending in Directory.GetFiles(Path.Combine(this.folder, "journal"), "*.started.json"))
                    {
                        var a = deserialize(SessionStore.ReadCommitted(pending));
                        ValidateRecoveredIdentity(a, pending, ".started.json");
                        if (a == null || a.session_id != plan.session_id || a.participant_id != config.participant_id || !plan.trials.Any(t => t.trial_id == a.trial_id)) throw new InvalidDataException("Invalid pending identity.");
                        if (committed.Any(x => x.attempt_id == a.attempt_id)) continue;
                        a.response_status = "invalid"; a.valid_for_primary_analysis = false; a.invalid_reason = "interrupted_before_commit"; a.commit_utc = DateTime.UtcNow.ToString("O");
                        string payload = json(a);
                        SessionStore.AtomicWrite(Path.Combine(this.folder, "journal", a.attempt_id + ".committed.json"), "{\"sha256\":\"" + SessionStore.Hash(payload) + "\",\"record\":" + payload + "}");
                        committed.Add(a);
                    }
                    // A partially appended projection is never used as the recovery cursor. Preserve it for audit.
                    foreach (string name in new[] { "trials.csv", "threats.csv", "angle_summary.csv" })
                        if (File.Exists(Path.Combine(this.folder, name))) File.Copy(Path.Combine(this.folder, name), Path.Combine(this.folder, name + ".recovery-" + Guid.NewGuid().ToString("N")), false);
                    RebuildTables(); Event("Paused", "recovered", "", "", "CSV rebuilt from verified attempt journal");
                }
                else
                {
                    SessionStore.AtomicWrite(Path.Combine(this.folder, "config.sha256"), configHash);
                    SessionStore.AtomicWrite(Path.Combine(this.folder, "plan.sha256"), planHash);
                    RebuildTables(); SaveSession(StudyState.Setup, 0);
                }
            }
            catch { sessionLock?.Dispose(); throw; }
        }
        public int RecoveryCursor()
        {
            var valid = new HashSet<string>(committed.Where(a => a.valid_for_primary_analysis).Select(a => a.trial_id));
            int cursor = 0; while (cursor < plan.trials.Length && valid.Contains(plan.trials[cursor].trial_id)) cursor++;
            if (cursor != valid.Count) throw new InvalidDataException("Noncontiguous valid trials; administrator review required.");
            return cursor;
        }
        static void ValidateRecoveredIdentity(StudyAttempt a, string path, string suffix)
        {
            if (a == null) throw new InvalidDataException("Missing attempt payload.");
            try { SessionStore.ValidateId(a.attempt_id); }
            catch (ArgumentException) { throw new InvalidDataException("Invalid attempt identifier."); }
            if (Path.GetFileName(path) != a.attempt_id + suffix) throw new InvalidDataException("Attempt filename/identifier mismatch.");
        }
        public void SaveSession(StudyState state, int completed)
        {
            EnsureOpen();
            var snapshot = new StudySnapshot { config = config, plan = plan, state = state.ToString(), completed_valid_trials = completed, simulation_mode = config.simulation_mode, updated_utc = DateTime.UtcNow.ToString("O"), config_sha256 = configHash, plan_sha256 = planHash };
            if (config.experiment_mode == "main_study")
            {
                snapshot.coordinate_system = "Unity world metres; moving FPS observer and clockwise camera yaw recorded per attempt in journal; +Z world north, +X world east";
                snapshot.event_onset = "live FPS threat event before synchronous haptic API request; physical onset unacknowledged; NO_VEST has no physical output";
                snapshot.response_policy = "manual_submit_only; no automatic response timeout; marker edits do not advance trials";
                snapshot.timing_policy = "pure-v5: seeded random delay in [3,5) seconds from session start/terminal commit; gameplay active during delay; no countdown/transition/rest/catch; one block of N threats per selected angle";
                if (plan.experiment_version == StudyPlan.EqualThreatMainVersion)
                {
                    snapshot.priority_policy = "none; distance order used only by the suppression filter";
                    snapshot.position_error_policy = "horizontal_xz; all submitted marks recorded in the journal and event JSON; use the event CSV for location scores";
                }
                else
                    snapshot.position_error_policy = "horizontal_xz; first submitted marker is priority response; all markers and existing FPS scores preserved in event JSON and csv subfolder";
            }
            SessionStore.AtomicWrite(Path.Combine(folder, "session.json"), json(snapshot));
        }
        public void Event(string state, string code, string trial, string attempt, string message)
        {
            EnsureOpen(); Append("system_events.jsonl", new[] { json(new StudySystemEvent { utc = DateTime.UtcNow.ToString("O"), state = state, code = code, trial_id = trial ?? "", attempt_id = attempt ?? "", severity = code == "fatal_error" ? "error" : "info", message = message ?? "" }) });
        }
        public void Commit(StudyAttempt a)
        {
            EnsureOpen(); SessionStore.ValidateId(a.attempt_id);
            a = a.Copy();
            if (committed.Any(r => r.attempt_id == a.attempt_id || (a.valid_for_primary_analysis && r.valid_for_primary_analysis && r.trial_id == a.trial_id))) throw new InvalidDataException("Duplicate terminal attempt.");
            string payload = json(a);
            SessionStore.AtomicWrite(Path.Combine(folder, "journal", a.attempt_id + ".committed.json"), "{\"sha256\":\"" + SessionStore.Hash(payload) + "\",\"record\":" + payload + "}");
            // Journal contains the full original response even if a later CSV append fails.
            committed.Add(a);
            Append("threats.csv", a.threats.Select(t => ThreatRow(a, t)));
            Append("trials.csv", new[] { TrialRow(a) });
            Event("Commit", "attempt_committed", a.trial_id, a.attempt_id, a.valid_for_primary_analysis ? "valid" : a.invalid_reason);
        }
        public void Begin(StudyAttempt a)
        {
            EnsureOpen(); SessionStore.ValidateId(a.attempt_id);
            if (committed.Any(r => r.attempt_id == a.attempt_id)) throw new InvalidDataException("Attempt already committed.");
            string payload = json(a);
            SessionStore.AtomicWrite(Path.Combine(folder, "journal", a.attempt_id + ".started.json"), "{\"sha256\":\"" + SessionStore.Hash(payload) + "\",\"record\":" + payload + "}");
        }
        public void Flush() { if (!disposed) WriteSummary(); } // Every append and atomic snapshot already flushes the underlying FileStream(true).
        public void Dispose() { if (disposed) return; sessionLock.Dispose(); disposed = true; }
        void EnsureOpen() { if (disposed) throw new ObjectDisposedException(nameof(StudyFileLog)); }
        void Append(string name, IEnumerable<string> rows)
        {
            using (var f = new FileStream(Path.Combine(folder, name), FileMode.Append, FileAccess.Write, FileShare.Read))
            using (var w = new StreamWriter(f, new UTF8Encoding(false))) { foreach (string row in rows) w.WriteLine(row); w.Flush(); f.Flush(true); }
        }
        void RebuildTables()
        {
            var ordered = committed.OrderBy(a => a.block_index).ThenBy(a => a.trial_index).ThenBy(a => a.commit_utc, StringComparer.Ordinal).ToArray();
            SessionStore.AtomicWrite(Path.Combine(folder, "threats.csv"), ThreatHeader + "\n" + string.Concat(ordered.SelectMany(a => a.threats.Select(t => ThreatRow(a, t) + "\n"))));
            SessionStore.AtomicWrite(Path.Combine(folder, "trials.csv"), TrialHeader + "\n" + string.Concat(ordered.Select(a => TrialRow(a) + "\n")));
            WriteSummary();
        }
        static object Value(bool present, object value) { return present ? value : null; }
        static string Bool(bool value) { return value ? "true" : "false"; }
        public static string TrialRow(StudyAttempt a)
        {
            bool singleTarget = a.has_ground_truth && !string.IsNullOrEmpty(a.ground_truth_threat_id);
            bool located = singleTarget && a.response_detected && a.has_response;
            bool singlePosition = a.response_detected && (a.response_marks == null || a.response_marks.Length == 0);
            return CsvTable.Line(a.participant_id, a.session_id, a.block_index, a.trial_index, a.trial_id, a.attempt_id, a.trial_type, a.scenario_id, a.scenario_seed,
                a.suppression_angle_deg, Value(singleTarget, a.ground_truth_threat_id), Value(singleTarget, a.ground_truth_direction_deg), Value(singleTarget, a.ground_truth_x_m), Value(singleTarget, a.ground_truth_y_m), Value(singleTarget, a.ground_truth_z_m),
                a.threat_count, a.suppressed_count, Bool(a.priority_threat_suppressed), Bool(a.device_ready), a.trial_started_utc, a.trial_start_monotonic_ms,
                a.response_status, Value(a.has_response, Bool(a.response_detected)), Value(singlePosition, a.response_direction_deg), Value(singlePosition, a.response_x_m), Value(singlePosition, a.response_y_m), Value(singlePosition, a.response_z_m), Value(a.has_response, a.response_monotonic_ms), Value(a.has_response, a.reaction_time_ms),
                Value(located, a.direction_error_deg), Value(located, a.position_error_m), Value(singleTarget && a.valid_for_primary_analysis, Bool(a.direction_correct)), Value(singleTarget && a.valid_for_primary_analysis, Bool(a.position_correct)), Value(singleTarget && a.valid_for_primary_analysis, Bool(a.joint_correct)),
                Value(a.valid_for_primary_analysis, a.presence_tp), Value(a.valid_for_primary_analysis, a.presence_fp), Value(a.valid_for_primary_analysis, a.presence_fn), Value(a.valid_for_primary_analysis, a.presence_tn), a.algorithm_version, a.session_seed, a.commit_utc, Bool(a.valid_for_primary_analysis), a.invalid_reason);
        }
        static string ThreatRow(StudyAttempt a, StudyThreat t)
        {
            return CsvTable.Line(a.participant_id, a.session_id, a.block_index, a.trial_id, a.attempt_id, t.threat_id, Bool(t.is_priority), t.position_x_m, t.position_y_m, t.position_z_m, t.distance_m, t.bearing_deg, t.enemy_type, Bool(t.occluded), t.priority_score, Bool(t.feedback_requested), Bool(t.feedback_suppressed), t.suppression_reason, t.haptic_intensity, t.haptic_duration_ms, t.haptic_command_utc, a.algorithm_version);
        }
        static object Ratio(double numerator, double denominator) { return denominator > 0 ? (object)(numerator / denominator) : "NA"; }
        static object Mean(IEnumerable<double> values) { var a = values.ToArray(); return a.Length > 0 ? (object)a.Average() : "NA"; }
        void WriteSummary()
        {
            var rows = new List<string> { SummaryHeader };
            for (int b = 1; b <= plan.assigned_order.Length; b++)
            {
                var all = committed.Where(a => a.block_index == b).ToArray(); var valid = all.Where(a => a.valid_for_primary_analysis).ToArray();
                var threat = valid.Where(a => a.has_ground_truth).ToArray(); var located = threat.Where(a => a.has_response && a.response_detected && !string.IsNullOrEmpty(a.ground_truth_threat_id)).ToArray();
                var candidates = valid.SelectMany(a => a.threats).Where(t => t.feedback_requested).ToArray(); var critical = candidates.Where(t => t.is_priority).ToArray();
                double tp = valid.Sum(a => a.presence_tp), fp = valid.Sum(a => a.presence_fp), fn = valid.Sum(a => a.presence_fn);
                bool catches = valid.Any(a => !a.has_ground_truth);
                rows.Add(CsvTable.Line(config.participant_id, plan.session_id, b, plan.assigned_order[b-1], config.threat_trials_per_angle, threat.Length, config.catch_trials_per_angle, valid.Length - threat.Length, valid.Length,
                    plan.experiment_version == StudyPlan.EqualThreatMainVersion ? "NA" : Ratio(threat.Count(a => a.joint_correct), threat.Length), Mean(located.Select(a => a.direction_error_deg)), Mean(located.Select(a => a.position_error_m)), Mean(valid.Where(a => a.has_response).Select(a => a.reaction_time_ms)),
                    Ratio(candidates.Count(t => t.feedback_suppressed && t.suppression_reason == "angle_filter"), candidates.Length), Ratio(critical.Count(t => t.feedback_suppressed), critical.Length),
                    catches ? Ratio(tp, tp + fp) : "NA", catches ? Ratio(tp, tp + fn) : "NA", catches && tp + fp > 0 && tp + fn > 0 && tp > 0 ? Ratio(2 * tp, 2 * tp + fp + fn) : "NA", valid.Count(a => a.response_status == "timeout"), all.Length - valid.Length));
            }
            SessionStore.AtomicWrite(Path.Combine(folder, "angle_summary.csv"), string.Join("\n", rows) + "\n");
        }
    }
}
