using System;
using System.Linq;
using System.Collections.Generic;

namespace GCCD.Dts.Recognition
{
    public static class StudyPlanner
    {
        static double[] AngleOrder(StudyConfig config, int row, string sessionId)
        {
            if (config.experiment_mode == "main_study" && config.order_strategy == "random_per_session")
            {
                // Session identity is saved with the plan, so each session can be replayed without relying on the allocation counter.
                var angles = (double[])config.angles_deg.Clone();
                int seed = unchecked((int)Convert.ToUInt32(SessionStore.Hash(sessionId).Substring(0, 8), 16));
                new StableRandom(seed).Shuffle(angles);
                return angles;
            }
            return ConditionScheduler.Order(row).Select(a => config.angles_deg[Array.IndexOf(ThreatPolicy.Conditions, a)]).ToArray();
        }
        public static double MainThreatDelaySeconds(PlannedStudyTrial trial)
        {
            return 3 + 2 * new StableRandom(unchecked(trial.scenario_seed ^ 0x6d2b79f5)).Unit();
        }
        public static void Validate(StudyConfig config, StudyPlan plan)
        {
            bool main = config.experiment_mode == "main_study";
            if (plan == null || plan.trials == null || plan.assigned_order == null || string.IsNullOrWhiteSpace(plan.session_id) || (plan.experiment_version != (main ? "pure-main-study-v5" : "recognition-a-automation-v1") && !(main && plan.experiment_version == StudyPlan.EqualThreatMainVersion)) || plan.scenario_bank_version != (main ? "pure-matched-sources-v1" : "stratified-static-banks-v1")) throw new ArgumentException("Unsupported or missing session plan.");
            int count = config.threat_trials_per_angle + config.catch_trials_per_angle;
            var expected = AngleOrder(config, plan.order_row, plan.session_id);
            if (plan.session_seed != config.random_seed || !plan.assigned_order.SequenceEqual(expected) || plan.trials.Length != expected.Length * count || plan.trials.Any(t => t == null || t.threats == null) || plan.trials.Select(t => t.trial_id).Distinct().Count() != plan.trials.Length) throw new ArgumentException("Session plan/config mismatch.");
            for (int b = 1; b <= expected.Length; b++)
            {
                var bank = plan.trials.Skip((b-1)*count).Take(count).ToArray();
                if (bank.Count(t => t.is_catch) != config.catch_trials_per_angle || bank.Where((t, i) => t.block_index != b || t.trial_index != i+1).Any()) throw new ArgumentException("Invalid trial counts/order.");
                foreach (var t in bank)
                {
                    SessionStore.ValidateId(t.trial_id);
                    if (t.is_catch ? t.threats.Length != 0 : t.threats.Length < (main ? config.minimum_threats_per_event : 1) || t.threats.Length > (main ? config.maximum_threats_per_event : 3)) throw new ArgumentException("Invalid source count.");
                    foreach (var source in t.threats) { if (source == null || source.distance_m <= 0) throw new ArgumentException("Invalid source."); source.ToThreat(); }
                    if (plan.experiment_version == StudyPlan.EqualThreatMainVersion)
                    {
                        if (!string.IsNullOrEmpty(t.expected_priority_threat_id) || t.threats.Any(x => x.is_priority || x.priority_score != 0))
                            throw new ArgumentException("Main study plans cannot designate a priority threat.");
                        continue;
                    }
                    var priority = t.threats.OrderBy(x => x.distance_m).ThenBy(x => x.threat_id, StringComparer.Ordinal).FirstOrDefault();
                    if ((priority == null ? "" : priority.threat_id) != t.expected_priority_threat_id) throw new ArgumentException("Invalid planned priority.");
                }
            }
        }
        public static StudyPlan Build(StudyConfig config, int row, string sessionId)
        {
            var errors = config.Problems();
            if (errors.Length > 0) throw new ArgumentException(string.Join("\n", errors));
            SessionStore.ValidateId(sessionId);
            var order = AngleOrder(config, row, sessionId);
            bool main = config.experiment_mode == "main_study";
            var trials = new List<PlannedStudyTrial>();
            int n = config.threat_trials_per_angle;
            for (int block = 1; block <= order.Length; block++)
            {
                var bank = new List<PlannedStudyTrial>();
                for (int i = 0; i < n + config.catch_trials_per_angle; i++)
                {
                    int seed = unchecked(config.random_seed + (config.experiment_mode == "main_study" ? 0 : block * 104729) + i * 65537);
                    var rng = new StableRandom(seed);
                    bool isCatch = i >= n;
                    // Every bank has the same counts of quadrants, range strata and 1/2/3 source events.
                    // Jitter and source layouts are unique across banks to reduce recognition of repeated scenes.
                    var sources = new List<StudyThreat>();
                    if (!isCatch)
                    {
                        double bearing = (i % 4) * 90 + 8 + 74 * rng.Unit();
                        double distance = new[] { 7.0, 15.0, 27.0 }[i % 3] + new[] { 4.0, 7.0, 6.0 }[i % 3] * rng.Unit();
                        int sourceCount = config.experiment_mode == "main_study" ? config.minimum_threats_per_event + i % (config.maximum_threats_per_event - config.minimum_threats_per_event + 1) : 1 + i % 3;
                        for (int j = 0; j < sourceCount; j++)
                        {
                            double d = j == 0 ? distance : distance + .5 + (35.5 - distance) * rng.Unit();
                            double b = j == 0 ? bearing : Angles.Normalize(bearing + (j == 1 ? 3 + 35 * rng.Unit() : 80 + 190 * rng.Unit()));
                            sources.Add(new StudyThreat { threat_id = "E" + (j + 1), position_x_m = Math.Sin(b * Math.PI / 180) * d, position_y_m = 1.7, position_z_m = Math.Cos(b * Math.PI / 180) * d, distance_m = d, bearing_deg = b, priority_score = main ? 0 : 1 / d, is_priority = !main && j == 0 });
                        }
                    }
                    bank.Add(new PlannedStudyTrial { scenario_id = "bank" + block + "-" + (isCatch ? "catch" : "threat") + "-" + i, scenario_seed = seed, block_index = block, is_catch = isCatch, expected_priority_threat_id = main || isCatch ? "" : "E1", threats = sources.ToArray() });
                }
                var shuffled = bank.ToArray(); new StableRandom(unchecked(config.random_seed + block * 524287)).Shuffle(shuffled);
                for (int i = 0; i < shuffled.Length; i++) { shuffled[i].trial_index = i + 1; shuffled[i].trial_id = "B" + block + "T" + (i + 1).ToString("D4"); trials.Add(shuffled[i]); }
            }
            var result = new StudyPlan { session_id = sessionId, order_row = config.order_strategy == "random_per_session" ? -1 : row, session_seed = config.random_seed, assigned_order = order, trials = trials.ToArray() };
            if (config.experiment_mode == "main_study") { result.experiment_version = StudyPlan.EqualThreatMainVersion; result.scenario_bank_version = "pure-matched-sources-v1"; }
            return result;
        }
    }
    public static class StudyScoring
    {
        public static StudyThreat[] ApplyPolicy(StudyThreat[] sources, double angle, bool outputRequested, int durationMs, double low, double high)
        {
            var policy = ThreatPolicy.ApplyAngle(sources.Select(t => t.ToThreat()), angle);
            string priority = policy.Selected.FirstOrDefault()?.Id;
            return sources.Select(source =>
            {
                var t = source.Copy(); var d = policy.Decisions.Single(x => x.Threat.Id == t.threat_id);
                t.is_priority = t.threat_id == priority; t.priority_score = 1 / t.distance_m;
                t.feedback_requested = true; t.feedback_suppressed = !d.Retained;
                t.suppression_reason = d.Retained ? "not_applicable" : "angle_filter";
                t.haptic_intensity = d.Retained && outputRequested ? DistanceEncoding.Intensity(t.distance_m, low, high) : 0;
                t.haptic_duration_ms = d.Retained && outputRequested ? durationMs : 0;
                return t;
            }).ToArray();
        }
        public static void Score(StudyAttempt a, StudyResponse response, double now, StudyConfig config)
        {
            a.has_response = response != null; a.response_detected = response != null && response.Detected;
            if (response != null) { a.response_monotonic_ms = now; a.reaction_time_ms = now - a.trial_start_monotonic_ms; }
            if (response?.Marks != null)
                a.response_marks = (MissionSpawnPoint[])response.Marks.Clone();
            else if (a.response_detected)
            {
                a.response_x_m = response.X; a.response_y_m = response.Y; a.response_z_m = response.Z;
                a.response_direction_deg = Angles.Bearing(response.X - a.observer_x_m, response.Z - a.observer_z_m, a.observer_yaw_deg);
                if (a.has_ground_truth)
                {
                    a.direction_error_deg = Angles.Difference(a.response_direction_deg, a.ground_truth_direction_deg);
                    double dx = response.X - a.ground_truth_x_m, dz = response.Z - a.ground_truth_z_m;
                    a.position_error_m = Math.Sqrt(dx * dx + dz * dz);
                    a.direction_correct = a.direction_error_deg <= config.direction_tolerance_deg;
                    a.position_correct = a.position_error_m <= config.position_tolerance_m;
                    a.joint_correct = a.direction_correct && a.position_correct;
                }
            }
            if (a.valid_for_primary_analysis)
            {
                a.presence_tp = a.has_ground_truth && a.response_detected ? 1 : 0;
                a.presence_fn = a.has_ground_truth && !a.response_detected ? 1 : 0;
                a.presence_fp = !a.has_ground_truth && a.response_detected ? 1 : 0;
                a.presence_tn = !a.has_ground_truth && !a.response_detected ? 1 : 0;
            }
        }
    }
}
