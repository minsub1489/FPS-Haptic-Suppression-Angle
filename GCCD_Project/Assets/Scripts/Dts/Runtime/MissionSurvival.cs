using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GCCD.Dts
{
    public sealed partial class ExperimentPlatform
    {
        public static string SurvivalDataRoot => Path.Combine(Application.persistentDataPath, "ExperimentData", "GAME_MODE");

        public void StartSurvival(string participant, SurvivalSettings settings, bool practice)
        {
            if (Phase != TrialPhase.Setup || GetComponent<MissionDemo>()) return;
            SessionStore.ValidateId(participant);
            settings = settings.Copy();
            if (practice) { settings.mode = SurvivalMode.Simultaneous; settings.minZombieCount = settings.maxZombieCount = 1; settings.angle = 0; settings.limit = 30; settings.firstWave = 3; }
            settings.Validate();
            ConnectEasy();
            if (settings.haptics && !ConnectionReady)
                throw new InvalidOperationException("bHaptics Player에서 조끼를 연결하거나 게임 설정에서 진동 사용을 끄세요.");

            var dataRoot = string.IsNullOrEmpty(DataRootOverride) ? SurvivalDataRoot : Path.Combine(DataRootOverride, "GAME_MODE");
            var session = new SurvivalRecording(dataRoot, participant, settings, practice, X40MappingVersion);
            StopMissionHaptics();
            StartMission();
            var mission = GetComponent<MissionDemo>();
            mission.Physical = settings.haptics;
            mission.HapticDurationMs = settings.durationMs;
            mission.Strengths = settings.Strengths;
            mission.survival = session;
        }
    }

    public sealed partial class MissionDemo
    {
        internal SurvivalRecording survival;
        public bool IsSurvival => survival != null;
        public bool SurvivalBetweenRounds { get; private set; } = true;
        public int SurvivalRoundNumber => survivalRound + 1;
        public int SurvivalRoundCount => survival.Rounds.Length;
        public int SurvivalPairNumber => survivalRound < 0 ? 0 : survival.Rounds[survivalRound].PairIndex;
        public int SurvivalPairCount => survival.PairCount;
        public int SurvivalHealth { get; private set; } = 100;
        public int SurvivalKills { get; private set; }
        public string SurvivalResult { get; private set; } = "";
        public string SurvivalFolder => survival.Folder;
        public double SurvivalSeconds => SurvivalBetweenRounds ? survivalEnd : Math.Min(survival.Limit, Math.Max(0, Now - survivalStarted));
        public bool CanStartSurvivalRound => SurvivalBetweenRounds && survivalRound + 1 < survival.Rounds.Length && !survivalSaveFailed;
        SurvivalSettings GameSettings => survival.Settings;
        public int SurvivalMaxHealth => GameSettings.health;
        public int SurvivalMagazine => GameSettings.magazine;
        public int SurvivalReserve { get; private set; }
        public float SurvivalReloadProgress => IsReloading
            ? Mathf.Clamp01(1f - (float)((reloadUntil - Now) / GameSettings.reloadSeconds)) : 0;
        readonly List<SurvivalZombie> survivalZombies = new List<SurvivalZombie>();
        readonly List<SurvivalProjectile> survivalProjectiles = new List<SurvivalProjectile>();
        readonly Dictionary<Collider, SurvivalZombie> survivalHitboxes = new Dictionary<Collider, SurvivalZombie>();
        Material survivalZombieMaterial, survivalProjectileMaterial;
        ZombieAudio.Clips survivalSounds;
        int survivalRound = -1, survivalWave, survivalRoundShots, survivalRoundHits;
        bool survivalSaveFailed;
        double survivalStarted, survivalEnd, nextCameraSample;
        SurvivalRecording.Cue pendingCue;
        SurvivalPlan.Round survivalCondition => survival.Rounds[survivalRound];

        sealed class SurvivalZombie
        {
            public ZombieVisual Visual;
            public ZombieAudio Audio;
            public Collider[] Hitboxes;
            public SurvivalRecording.ThreatRow Trace;
            public Vector3 Ground;
            public double NextAttack, AlignedSince = -1, TurningSince = -1, LastError;
        }

        sealed class SurvivalProjectile
        {
            public GameObject Visual;
            public LineRenderer Trail;
            public SurvivalZombie Source;
            public Vector3 Position, Velocity;
            public double SpawnedAt;
        }

        public bool StartNextSurvivalRound()
        {
            if (!IsSurvival || !CanStartSurvivalRound) return false;
            if (Physical && !Owner.MainDeviceConnected)
            {
                Owner.ConnectEasy();
                SurvivalResult = "조끼를 연결한 후 다시 시작하세요.";
                return false;
            }

            ClearSurvivalProjectiles();
            foreach (var zombie in survivalZombies)
                if (zombie.Visual) { zombie.Visual.gameObject.SetActive(false); Destroy(zombie.Visual.gameObject); }
            survivalZombies.Clear();
            survivalHitboxes.Clear();
            survivalRound++;
            survivalWave = 0;
            SurvivalHealth = GameSettings.health;
            SurvivalReserve = GameSettings.reserve;
            SurvivalKills = 0;
            survivalRoundShots = fired;
            survivalRoundHits = hits;
            pendingCue = null;
            nextCameraSample = 0;
            yaw = pitch = recoil = 0;
            aimBlend = 0;
            ammo = GameSettings.magazine;
            reloadUntil = flashUntil = lastHit = 0;
            transform.SetPositionAndRotation(ArenaCenter, Quaternion.identity);
            SurvivalResult = "";
            SurvivalBetweenRounds = false;
            ApplyPause(false, false);
            survivalStarted = Now;
            nextShot = Now + .15;
            survival.CaptureCamera(SurvivalRoundNumber, 0, yaw, pitch, "respawn");
            return true;
        }

        void UpdateSurvivalControls()
        {
            if (SurvivalBetweenRounds) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                SetPaused(!paused);
                return;
            }
            if (paused) return;

            float sensitivity = GameSettings.lookSensitivity * (aiming ? 5f/9f : 1f);
            yaw += Input.GetAxis("Mouse X") * sensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity, -75, 75);
            transform.rotation = Quaternion.Euler(pitch - recoil * .35f, yaw, 0);
            try { TickSurvival(Time.deltaTime); }
            catch (Exception e)
            {
                Debug.LogException(e);
                FinishSurvivalRound("runtime_error");
            }
            if (paused) return;
            Physics.SyncTransforms();
            SetAiming(Input.GetMouseButton(1));
            if (Input.GetMouseButton(0)) Fire(transform.forward);
            if (Input.GetKeyDown(KeyCode.R)) Reload();
            StepWeapon(Time.deltaTime);
        }

        void TickSurvival(float dt)
        {
            double seconds = SurvivalSeconds;
            if (Physical)
            {
                if (!Owner.MainDeviceConnected) { FinishSurvivalRound("device_disconnected"); return; }
                if (pendingCue != null && !ObserveSurvivalCue(seconds)) return;
            }
            if (seconds >= survival.Limit) { FinishSurvivalRound("time_limit"); return; }
            if (seconds >= nextCameraSample)
            {
                survival.CaptureCamera(SurvivalRoundNumber, seconds, yaw, pitch, "sample");
                nextCameraSample = seconds + .05;
            }

            // Paired rounds share the same wave layout. Haptics fire when enemies attack, filtered by the suppression angle.
            var roundWaves = survival.WavesForRound(SurvivalRoundNumber);
            if (survivalWave < roundWaves.Length && seconds >= roundWaves[survivalWave].At)
            {
                var wave = roundWaves[survivalWave];
                var hapticTargets = wave.HapticTargets(survivalCondition.Angle);
                var hapticIds = new HashSet<string>(hapticTargets.Select(spawn => spawn.Id), StringComparer.Ordinal);
                survivalWave++;
                double born = Now;
                foreach (var spawn in wave.Candidates)
                    SpawnSurvivalZombie(wave, spawn, seconds, born, !hapticIds.Contains(spawn.Id));
            }

            List<SurvivalZombie> attackers = null;
            foreach (var zombie in survivalZombies)
            {
                if (!zombie.Visual) continue;
                if (zombie.Visual.IsDead)
                {
                    bool wasSettled = zombie.Visual.IsSettled;
                    zombie.Visual.Present(Now);
                    zombie.Audio.Fall(Now, !wasSettled && zombie.Visual.IsSettled, zombie.Visual.HeadPosition, zombie.Ground.y);
                    if (zombie.Visual.CorpseExpired(Now)) Destroy(zombie.Visual.gameObject);
                    continue;
                }
                double age = seconds - zombie.Trace.Onset;
                var direction = -zombie.Ground;
                if (direction.sqrMagnitude > .01f)
                    zombie.Visual.transform.rotation = Quaternion.LookRotation(direction);
                bool emerged = age >= GameSettings.riseSeconds;
                float sunk = Mathf.Lerp(-1.84f, 0, (float)(age / GameSettings.riseSeconds));
                zombie.Visual.transform.position = zombie.Ground + Vector3.up * sunk;
                zombie.Visual.Present(Now);
                if (emerged) zombie.Audio.Approach(Now, false);
                MeasureSurvivalLook(zombie, seconds);
                if (emerged && seconds >= zombie.NextAttack)
                {
                    LaunchSurvivalProjectile(zombie, seconds);
                    zombie.Audio.Attack();
                    zombie.NextAttack = seconds + GameSettings.attackInterval;
                    attackers ??= new List<SurvivalZombie>();
                    attackers.Add(zombie);
                }
            }

            if (attackers != null && !PlaySurvivalAttackCue(attackers, seconds)) return;
            StepSurvivalProjectiles(dt, seconds);
        }

        void LaunchSurvivalProjectile(SurvivalZombie zombie, double seconds)
        {
            if (!survivalProjectileMaterial)
                survivalProjectileMaterial = Emissive("Zombie projectile", new Color(1f, .24f, .06f), new Color(3.2f, .65f, .1f), .1f);

            Vector3 toCenter = -zombie.Ground;
            Vector3 forward = toCenter.sqrMagnitude > .01f ? toCenter.normalized : Vector3.forward;
            Vector3 origin = zombie.Ground + Vector3.up * 1.35f + forward * .45f;
            Vector3 target = new Vector3(0, 1.48f, 0);
            Vector3 velocity = (target - origin).normalized * GameSettings.projectileSpeed;

            var projectile = new GameObject("Zombie projectile");
            projectile.transform.SetParent(world.transform);
            projectile.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(velocity));

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Projectile core";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(projectile.transform, false);
            core.transform.localScale = new Vector3(.20f, .20f, .34f);
            core.GetComponent<Renderer>().sharedMaterial = survivalProjectileMaterial;

            var trail = Line("Projectile trail", projectile.transform, particleGlow, .14f);
            trail.endWidth = .02f;
            trail.useWorldSpace = true;
            trail.positionCount = 2;
            trail.startColor = new Color(1f, .45f, .1f, .85f);
            trail.endColor = new Color(1f, .1f, .02f, 0f);
            trail.SetPosition(0, origin);
            trail.SetPosition(1, origin);

            survivalProjectiles.Add(new SurvivalProjectile {
                Visual = projectile, Trail = trail, Source = zombie,
                Position = origin, Velocity = velocity, SpawnedAt = seconds
            });
        }

        void StepSurvivalProjectiles(float dt, double seconds)
        {
            Vector3 target = new Vector3(0, 1.48f, 0);
            const float hitRadius = .55f;
            for (int i = survivalProjectiles.Count - 1; i >= 0; i--)
            {
                var p = survivalProjectiles[i];
                if (!p.Visual) { survivalProjectiles.RemoveAt(i); continue; }
                Vector3 next = p.Position + p.Velocity * dt;
                bool hitPlayer = (next - target).sqrMagnitude <= hitRadius * hitRadius
                    || Vector3.Dot(target - next, p.Velocity) <= 0;
                if (hitPlayer)
                {
                    Destroy(p.Visual);
                    survivalProjectiles.RemoveAt(i);
                    SurvivalHealth = Math.Max(0, SurvivalHealth - GameSettings.attackDamage);
                    p.Source.Trace.Attacks++;
                    if (SurvivalHealth == 0) { FinishSurvivalRound("death"); return; }
                    continue;
                }
                p.Position = next;
                p.Visual.transform.position = next;
                float tailLen = Mathf.Min(1.1f, (float)((seconds - p.SpawnedAt) * GameSettings.projectileSpeed));
                p.Trail.SetPosition(0, next);
                p.Trail.SetPosition(1, next - p.Velocity.normalized * tailLen);
            }
        }

        void ClearSurvivalProjectiles()
        {
            foreach (var p in survivalProjectiles)
                if (p.Visual) Destroy(p.Visual);
            survivalProjectiles.Clear();
        }

        void SpawnSurvivalZombie(SurvivalPlan.Wave wave, SurvivalPlan.Spawn spawn, double seconds, double born, bool hapticSuppressed)
        {
            if (!survivalZombieMaterial)
            {
                survivalZombieMaterial = Resources.Load<Material>("Defense/Zombie/Zombie");
                if (!survivalZombieMaterial) throw new InvalidOperationException("좀비 모델의 재질을 찾을 수 없습니다.");
            }
            var point = spawn.ToThreat(0, 0);
            var ground = new Vector3((float)point.X, 0, (float)point.Z);
            var target = new GameObject($"Zombie {spawn.Id}");
            target.transform.SetParent(world.transform);
            target.transform.position = ground;
            var visual = target.AddComponent<ZombieVisual>();
            visual.Initialize(survivalZombieMaterial, born, GameSettings.zombieSpeed, wave.Id + spawn.SlotIndex);
            var hitboxes = visual.CreateHitboxes();

            double error = Angles.Difference(yaw, spawn.Bearing);
            var trace = new SurvivalRecording.ThreatRow {
                Id = spawn.Id, Wave = wave.Id, Round = SurvivalRoundNumber, Bearing = spawn.Bearing,
                X = ground.x, Z = ground.z, Distance = spawn.Radius, Scheduled = wave.At, Onset = seconds,
                Yaw = yaw, InitialError = error, AlreadyFacing = error <= 10, HapticSuppressed = hapticSuppressed
            };
            var audio = new ZombieAudio(target.transform, survivalSounds, GameSettings.zombieSpeed, wave.Id + spawn.SlotIndex,
                born + GameSettings.riseSeconds);
            var state = new SurvivalZombie { Ground = ground, Visual = visual, Audio = audio, Hitboxes = hitboxes, Trace = trace,
                NextAttack = seconds + GameSettings.attackGrace, LastError = error };
            if (trace.AlreadyFacing) state.AlignedSince = seconds;
            target.transform.position = ground + Vector3.down * 1.84f;
            survivalZombies.Add(state);
            foreach (var hitbox in hitboxes) survivalHitboxes.Add(hitbox, state);
            survival.Threats.Add(trace);
        }

        Threat ToAttackThreat(SurvivalZombie zombie)
        {
            double bearing = Angles.Bearing(zombie.Ground.x, zombie.Ground.z, yaw);
            double distance = new Vector2(zombie.Ground.x, zombie.Ground.z).magnitude;
            return new Threat(zombie.Trace.Id, true, true, true,
                zombie.Ground.x, transform.position.y, zombie.Ground.z, distance, bearing);
        }

        bool PlaySurvivalAttackCue(List<SurvivalZombie> attackers, double seconds)
        {
            var threats = attackers.Select(ToAttackThreat).ToArray();
            var retainedIds = new HashSet<string>(
                ThreatPolicy.ApplyAngle(threats, survivalCondition.Angle).Kept.Select(t => t.Id),
                StringComparer.Ordinal);
            var retained = threats.Where(t => retainedIds.Contains(t.Id)).ToArray();
            var cue = new SurvivalRecording.Cue {
                Round = SurvivalRoundNumber, Wave = attackers.Max(z => z.Trace.Wave), Seconds = seconds,
                Count = retained.Length, CandidateCount = attackers.Count,
                RequestedIds = string.Join("|", retained.Select(t => t.Id)), DurationMs = HapticDurationMs
            };
            survival.Cues.Add(cue);
            if (!Physical) { cue.Status = "NO_VEST"; return true; }
            if (pendingCue != null && !pendingCue.Confirmed.HasValue)
                pendingCue.Status = "SUPERSEDED";
            Owner.StopMissionHaptics();
            var receipt = Owner.MissionPulse(retained, true, Strengths, HapticDurationMs);
            cue.Status = receipt.status;
            if (!receipt.submitted) { FinishSurvivalRound("haptic_output_failed"); return false; }
            pendingCue = cue;
            return true;
        }

        bool ObserveSurvivalCue(double seconds)
        {
            if (pendingCue.Confirmed.HasValue) return true;
            if (Owner.MainPlayerOutputActive) pendingCue.Confirmed = seconds;
            else if (seconds - pendingCue.Seconds >= Math.Min(1, HapticDurationMs / 1000.0 + .08))
            {
                pendingCue.Status = "PLAYER_NOT_OBSERVED";
                FinishSurvivalRound("haptic_unconfirmed");
                return false;
            }
            return true;
        }

        void MeasureSurvivalLook(SurvivalZombie zombie, double seconds)
        {
            var trace = zombie.Trace;
            double error = Angles.Difference(yaw, trace.Bearing);
            if (!trace.AlreadyFacing && !trace.Turn.HasValue)
            {
                if (zombie.LastError - error > .06)
                {
                    if (zombie.TurningSince < 0) zombie.TurningSince = seconds;
                    if (seconds - zombie.TurningSince >= .05 && trace.InitialError - error >= 2)
                        trace.Turn = zombie.TurningSince;
                }
                else zombie.TurningSince = -1;
            }
            if (!trace.Acquired.HasValue)
            {
                if (error > 10) zombie.AlignedSince = -1;
                else if (zombie.AlignedSince < 0) zombie.AlignedSince = seconds;
                else if (seconds - zombie.AlignedSince >= .1) trace.Acquired = seconds;
            }
            zombie.LastError = error;
        }

        bool HitSurvivalZombie(Collider collider)
        {
            if (!survivalHitboxes.TryGetValue(collider, out var zombie)) return false;
            double seconds = SurvivalSeconds;
            zombie.Trace.FirstHit = seconds;
            zombie.Trace.Killed = seconds;
            hits++;
            lastHit = Now;
            SurvivalKills++;
            foreach (var hitbox in zombie.Hitboxes)
            {
                survivalHitboxes.Remove(hitbox);
                hitbox.enabled = false;
            }
            zombie.Visual.Die(Now, zombie.Ground.y);
            zombie.Audio.Hit(Now);
            return true;
        }

        void FinishSurvivalRound(string reason)
        {
            if (!IsSurvival || SurvivalBetweenRounds) return;
            survivalEnd = SurvivalSeconds;
            SurvivalBetweenRounds = true;
            ApplyPause(true, true);
            survival.CaptureCamera(SurvivalRoundNumber, survivalEnd, yaw, pitch, "round_end");
            try
            {
                survival.SaveRound(SurvivalRoundNumber, survivalEnd, reason, SurvivalHealth,
                    fired - survivalRoundShots, hits - survivalRoundHits, SurvivalKills);
                SurvivalResult = (reason == "death" ? "사망" : reason == "time_limit" ? "생존 완료" :
                    reason == "aborted" ? "중단" : "기술 오류 · " + reason)
                    + $" · {survivalEnd:F1}초 생존 · 좀비 {SurvivalKills}마리 처치";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                survivalSaveFailed = true;
                SurvivalResult = "결과 저장 실패 · 저장 공간과 폴더 권한을 확인하세요.";
                Debug.LogException(e);
            }
        }

        void RefillSurvivalMagazine()
        {
            int missing = GameSettings.magazine - ammo;
            int transfer = SurvivalReserve < 0 ? missing : Math.Min(missing, SurvivalReserve);
            ammo += transfer;
            if (SurvivalReserve >= 0) SurvivalReserve -= transfer;
        }

        void PauseSurvivalAudio(bool paused)
        {
            foreach (var zombie in survivalZombies)
                if (zombie.Visual) zombie.Audio.SetPaused(paused);
        }

        void PauseSurvival()
        {
            if (SurvivalBetweenRounds || paused) return;
            if (pendingCue != null && !pendingCue.Confirmed.HasValue)
            {
                pendingCue.Status = "INTERRUPTED";
                FinishSurvivalRound("haptic_interrupted");
                return;
            }
            ApplyPause(true, true);
        }
    }
}
