using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace GCCD.Dts
{
    public static class SurvivalPlan
    {
        public const double LimitSeconds = 180;

        public struct Round
        {
            public bool Single;
            public int Angle;
            public int PairIndex;
            public string PairOrder;
            public int PairRound;
            public string Pattern => Single ? "single" : "simultaneous";
        }

        public struct Spawn
        {
            public string Id;
            public int SlotIndex;
            public double Bearing, Radius;

            public Threat ToThreat(double height, double yaw)
            {
                double radians = Bearing * Math.PI / 180;
                return new Threat(Id, true, true, true, Radius * Math.Sin(radians), height,
                    Radius * Math.Cos(radians), Radius, Bearing - yaw);
            }
        }

        public struct Wave
        {
            public int Id;
            public double At;
            public Spawn[] Candidates;

            public Spawn[] HapticTargets(int angle)
            {
                var kept = ThreatPolicy.ApplyAngle(Candidates.Select(spawn => spawn.ToThreat(0, 0)), angle).Kept;
                var retainedIds = new HashSet<string>(kept.Select(threat => threat.Id), StringComparer.Ordinal);
                return Candidates.Where(spawn => retainedIds.Contains(spawn.Id)).ToArray();
            }
        }

        public static Round[] Rounds(int candidate, int allocation)
        {
            if (candidate < 1 || candidate > 180 || allocation < 0)
                throw new ArgumentException("Invalid survival comparison.");
            bool candidateFirst = allocation % 2 == 1;
            string order = candidateFirst ? "B" : "A";
            return new[] {
                new Round { Angle = candidateFirst ? candidate : 0, PairIndex = 1, PairOrder = order, PairRound = 1 },
                new Round { Angle = candidateFirst ? 0 : candidate, PairIndex = 1, PairOrder = order, PairRound = 2 }
            };
        }

        public static Round[] ComparisonSequence(int candidate, int totalPairs)
        {
            if (candidate < 1 || candidate > 180 || totalPairs < 2 || totalPairs > 100 || totalPairs % 2 != 0)
                throw new ArgumentException("Invalid survival comparison sequence.");
            int half = totalPairs / 2;
            var orders = new string[totalPairs];
            for (int i = 0; i < half; i++)
            {
                orders[i] = "A";
                orders[half + i] = "B";
            }
            for (int i = orders.Length - 1; i > 0; i--)
            {
                int j = CryptoRandomInt(i + 1);
                string tmp = orders[i];
                orders[i] = orders[j];
                orders[j] = tmp;
            }
            var rounds = new Round[totalPairs * 2];
            for (int p = 0; p < totalPairs; p++)
            {
                string order = orders[p];
                bool candidateFirst = order == "B";
                rounds[p * 2] = new Round {
                    Angle = candidateFirst ? candidate : 0, PairIndex = p + 1, PairOrder = order, PairRound = 1
                };
                rounds[p * 2 + 1] = new Round {
                    Angle = candidateFirst ? 0 : candidate, PairIndex = p + 1, PairOrder = order, PairRound = 2
                };
            }
            return rounds;
        }

        public static Wave[] WavesForPair(SurvivalSettings settings, int pairIndex, bool practice = false)
        {
            if (practice || pairIndex <= 1) return Waves(settings, practice);
            var pairSettings = settings.Copy();
            pairSettings.seed = unchecked(settings.seed + (pairIndex - 1) * 0x45d9f3b);
            return Waves(pairSettings, false);
        }

        public static int NextComparisonSlot(string bagPath)
        {
            var remaining = new List<int>();
            try
            {
                if (File.Exists(bagPath))
                {
                    foreach (var token in File.ReadAllText(bagPath).Split(new[] { ',', '\n', '\r', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                        if (token == "0" || token == "1") remaining.Add(token == "1" ? 1 : 0);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            if (remaining.Count == 0)
            {
                int half = CryptoRandomInt(2) == 0 ? 2 : 3;
                for (int i = 0; i < half; i++) { remaining.Add(0); remaining.Add(1); }
                for (int i = remaining.Count - 1; i > 0; i--)
                {
                    int j = CryptoRandomInt(i + 1);
                    int tmp = remaining[i];
                    remaining[i] = remaining[j];
                    remaining[j] = tmp;
                }
            }

            int next = remaining[0];
            remaining.RemoveAt(0);
            try
            {
                string dir = Path.GetDirectoryName(bagPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                SessionStore.AtomicWrite(bagPath, string.Join(",", remaining));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return next;
        }

        static int CryptoRandomInt(int maxExclusive)
        {
            using (var rng = RandomNumberGenerator.Create())
            {
                var bytes = new byte[4];
                uint limit = uint.MaxValue - (uint.MaxValue % (uint)maxExclusive);
                uint value;
                do
                {
                    rng.GetBytes(bytes);
                    value = BitConverter.ToUInt32(bytes, 0);
                } while (value >= limit);
                return (int)(value % (uint)maxExclusive);
            }
        }

        public static Wave[] Waves(SurvivalSettings settings, bool practice = false)
        {
            var bearingRandom = new StableRandom(settings.seed);
            var distanceRandom = new StableRandom(settings.seed ^ 0x05a17d15);
            var countRandom = new StableRandom(settings.seed ^ 0x6d2b79f5);
            int countRange = settings.maxZombieCount - settings.minZombieCount + 1;
            double innerArea = settings.nearRadius * settings.nearRadius;
            double areaSpan = settings.farRadius * settings.farRadius - innerArea;
            var waves = new List<Wave>();
            for (double at = settings.firstWave; at < settings.limit; at += settings.cadence)
            {
                int id = waves.Count + 1;
                int count = practice ? 1 : settings.minZombieCount + (int)(countRandom.Unit() * countRange);
                var candidates = new Spawn[count];
                for (int i = 0; i < candidates.Length; i++)
                {
                    candidates[i] = new Spawn {
                        Id = $"W{id:D2}-z{i+1:D2}", SlotIndex = i + 1,
                        Bearing = practice ? 0 : bearingRandom.Unit() * 360,
                        // Uniform radius squared gives equal odds per unit of area.
                        Radius = Math.Sqrt(innerArea + distanceRandom.Unit() * areaSpan)
                    };
                }
                waves.Add(new Wave { Id = id, At = at, Candidates = candidates });
                if (practice) break;
            }
            return waves.ToArray();
        }
    }
}
