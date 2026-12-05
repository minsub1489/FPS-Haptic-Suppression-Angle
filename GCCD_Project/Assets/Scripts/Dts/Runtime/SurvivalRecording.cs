using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GCCD.Dts
{
    internal sealed class SurvivalRecording
    {
        public readonly SurvivalPlan.Round[] Rounds;
        readonly SurvivalPlan.Wave[][] pairWaves;
        public int PairCount => pairWaves.Length;
        public readonly string Folder;
        public readonly bool Practice;
        public readonly SurvivalSettings Settings;
        public double Limit => Settings.limit;
        public readonly List<ThreatRow> Threats = new List<ThreatRow>();
        public readonly List<Cue> Cues = new List<Cue>();
        readonly List<string> camera = new List<string>();
        readonly List<RoundResult> outcomes = new List<RoundResult>();
        readonly string id, participant;
        readonly bool physical;

        public sealed class ThreatRow
        {
            public string Id;
            public int Round, Wave, Attacks;
            public double Bearing, InitialError, Onset, Scheduled, X, Z, Distance, Yaw;
            public bool AlreadyFacing, HapticSuppressed;
            public double? Turn, Acquired, FirstHit, Killed;
        }

        public sealed class Cue
        {
            public string Status, RequestedIds;
            public int Round, Wave, Count, CandidateCount, DurationMs;
            public double Seconds;
            public double? Confirmed;
        }

        sealed class RoundResult
        {
            public int Round, Health, Shots, Hits, Kills;
            public double Seconds;
            public string Reason;
            public bool Valid => Reason == "death" || Reason == "time_limit";
        }

        [Serializable] sealed class Metadata
        {
            public string mode, session_id, participant_id, created_utc, application_version, mapping, algorithm;
            public int seed, candidate_angle_deg, duration_ms, ordering_slot, comparison_count, near_strength, mid_strength, far_strength;
            public bool haptics, practice;
            public int[] angle_order_deg;
            public string[] pair_order;
            public SurvivalSettings settings;
        }

        public SurvivalPlan.Wave[] WavesForRound(int roundNumber)
        {
            int pair = Rounds[roundNumber - 1].PairIndex;
            return pairWaves[pair > 0 ? pair - 1 : 0];
        }

        public SurvivalRecording(string root, string participant, SurvivalSettings settings, bool practice, string mapping)
        {
            this.participant = participant;
            physical = settings.haptics;
            Settings = settings;
            Practice = practice;
            if (practice)
            {
                Rounds = new[] { new SurvivalPlan.Round { Angle = 0, Single = true, PairIndex = 1, PairOrder = "", PairRound = 0 } };
                pairWaves = new[] { SurvivalPlan.Waves(settings, true) };
            }
            else if (settings.mode == SurvivalMode.Comparison)
            {
                Rounds = SurvivalPlan.ComparisonSequence(settings.angle, settings.comparisonCount);
                pairWaves = Enumerable.Range(1, settings.comparisonCount)
                    .Select(pair => SurvivalPlan.WavesForPair(settings, pair, false)).ToArray();
            }
            else
            {
                Rounds = new[] { new SurvivalPlan.Round { Angle = settings.angle, PairIndex = 1, PairOrder = "", PairRound = 0 } };
                pairWaves = new[] { SurvivalPlan.Waves(settings, false) };
            }
            id = DateTime.UtcNow.ToString("yyyyMMddTHHmmss", CultureInfo.InvariantCulture) + "_" + Guid.NewGuid().ToString("N").Substring(0,8);
            Folder = Path.Combine(root, id + "_" + participant);
            Directory.CreateDirectory(Folder);
            string[] pairOrder = settings.mode == SurvivalMode.Comparison && !practice
                ? Rounds.Where(round => round.PairRound == 1).Select(round => round.PairOrder).ToArray()
                : new string[0];
            var metadata = new Metadata {
                mode = "GAME_MODE", session_id = id, participant_id = participant, created_utc = DateTime.UtcNow.ToString("O"),
                application_version = Application.version, mapping = mapping, algorithm = "center-survival-v10",
                seed = settings.seed, candidate_angle_deg = settings.angle, duration_ms = settings.durationMs,
                ordering_slot = Rounds.Length == 2 ? (Rounds[0].Angle == 0 ? 0 : 1) : -1,
                comparison_count = settings.mode == SurvivalMode.Comparison && !practice ? settings.comparisonCount : 0,
                near_strength = settings.nearStrength, mid_strength = settings.middleStrength, far_strength = settings.farStrength,
                haptics = physical, practice = practice,
                angle_order_deg = Rounds.Select(round => round.Angle).ToArray(),
                pair_order = pairOrder,
                settings = Settings
            };
            SessionStore.AtomicWrite(Path.Combine(Folder,"session.json"), JsonUtility.ToJson(metadata,true));
            var planned = new List<string>();
            for (int i = 0; i < Rounds.Length; i++)
                foreach (var wave in WavesForRound(i + 1))
                {
                    var round = Rounds[i];
                    var hapticIds = new HashSet<string>(wave.HapticTargets(round.Angle).Select(spawn => spawn.Id), StringComparer.Ordinal);
                    foreach (var spawn in wave.Candidates)
                        planned.Add(Row(i+1,round.Pattern,round.Angle,wave.Id,"annulus",wave.At,
                            spawn.Bearing,spawn.Radius,spawn.SlotIndex,spawn.Id,true,!hapticIds.Contains(spawn.Id)));
                }
            Write("planned_waves.csv","round_index,spawn_pattern,suppression_angle_deg,wave_id,slot,scheduled_s,bearing_deg,radius_m,slot_index,threat_id,spawn_selected,haptic_suppressed",planned);
            SaveTables();
        }

        public void CaptureCamera(int round, double seconds, float yaw, float pitch, string action)
        {
            camera.Add(Row(round,seconds,Angles.Normalize(yaw),pitch,action));
        }

        public void SaveRound(int round, double seconds, string reason, int health, int shots, int hits, int kills)
        {
            outcomes.Add(new RoundResult { Round=round, Seconds=seconds, Reason=reason, Health=health, Shots=shots, Hits=hits, Kills=kills });
            SaveTables();
        }

        void SaveTables()
        {
            Write("threats.csv",
                "round_index,wave_id,threat_id,slot,scheduled_s,onset_s,spawn_x_m,spawn_z_m,distance_m,bearing_world_deg,camera_yaw_at_onset_deg,initial_yaw_error_deg,already_facing,attack_eligible_s,turn_latency_s,acquisition_latency_s,hit_latency_s,kill_latency_s,attacks,haptic_suppressed",
                Threats.Select(t => Row(t.Round,t.Wave,t.Id,"annulus",t.Scheduled,t.Onset,t.X,t.Z,t.Distance,t.Bearing,Angles.Normalize(t.Yaw),t.InitialError,
                    t.AlreadyFacing,t.Onset+Settings.attackGrace,t.Turn-t.Onset,t.Acquired-t.Onset,t.FirstHit-t.Onset,t.Killed-t.Onset,t.Attacks,t.HapticSuppressed)));
            Write("camera.csv","round_index,elapsed_s,yaw_deg,pitch_deg,event",camera);
            Write("haptics.csv","round_index,wave_id,onset_s,threat_count,retained_threat_ids,duration_ms,status,player_confirmation_s,candidate_count",
                Cues.Select(c => Row(c.Round,c.Wave,c.Seconds,c.Count,c.RequestedIds,c.DurationMs,c.Status,c.Confirmed,c.CandidateCount)));
            Write("comparison.csv","spawn_pattern,baseline_survival_s,candidate_survival_s,difference_s,eligible,pair_index,pair_order",
                Settings.mode != SurvivalMode.Comparison || Practice
                    ? Enumerable.Empty<string>()
                    : Enumerable.Range(1, Settings.comparisonCount).Select(ComparisonRow));
            // Publish the completed round list after its supporting tables.
            Write("rounds.csv","round_index,spawn_pattern,suppression_angle_deg,haptics,practice,survival_s,died,reached_time_limit,end_reason,valid,health_left,shots,hits,kills,waves_reached,pair_index,pair_order,pair_round",
                outcomes.Select(r => Row(r.Round,Rounds[r.Round-1].Pattern,Rounds[r.Round-1].Angle,physical,Practice,r.Seconds,
                    r.Reason=="death",r.Reason=="time_limit",r.Reason,r.Valid,r.Health,r.Shots,r.Hits,r.Kills,
                    Threats.Where(t => t.Round==r.Round).Select(t=>t.Wave).Distinct().Count(),
                    Rounds[r.Round-1].PairIndex,Rounds[r.Round-1].PairOrder,Rounds[r.Round-1].PairRound)));
        }

        string ComparisonRow(int pairIndex)
        {
            var baseline = outcomes.SingleOrDefault(r => Rounds[r.Round-1].PairIndex == pairIndex && Rounds[r.Round-1].Angle == 0);
            var candidate = outcomes.SingleOrDefault(r => Rounds[r.Round-1].PairIndex == pairIndex && Rounds[r.Round-1].Angle > 0);
            string pairOrder = Rounds.First(r => r.PairIndex == pairIndex).PairOrder;
            bool eligible = physical && baseline?.Valid == true && candidate?.Valid == true
                && Cues.Where(c=>c.Round==baseline.Round || c.Round==candidate.Round).All(c=>c.Confirmed.HasValue || c.Status == "SUPERSEDED");
            double? difference = eligible ? candidate.Seconds-baseline.Seconds : (double?)null;
            return Row("simultaneous", baseline?.Seconds, candidate?.Seconds, difference, eligible, pairIndex, pairOrder);
        }

        string Row(params object[] values) => CsvTable.Line(new object[] { participant,id }.Concat(values).ToArray());
        void Write(string file, string columns, IEnumerable<string> rows)
        {
            string header = "participant_id,session_id," + columns;
            SessionStore.AtomicWrite(Path.Combine(Folder,file), string.Join("\n", new[] { header }.Concat(rows)) + "\n");
        }
    }
}
