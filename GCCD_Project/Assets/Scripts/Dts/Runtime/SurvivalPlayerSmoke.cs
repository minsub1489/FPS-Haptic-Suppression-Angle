using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace GCCD.Dts
{
    // Runs only when explicitly requested by the automated player check.
    public sealed class SurvivalPlayerSmoke : MonoBehaviour
    {
        [Serializable] sealed class OrderMetadata { public int[] angle_order_deg; public string[] pair_order; public int comparison_count; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"--survival-smoke-test") < 0) return;
            var owner = FindFirstObjectByType<ExperimentPlatform>();
            if (owner) owner.gameObject.AddComponent<SurvivalPlayerSmoke>();
        }

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(.5f);
            var args = Environment.GetCommandLineArgs();
            int option = Array.IndexOf(args,"--survival-smoke-output");
            if (option < 0 || option+1 == args.Length) { Application.Quit(1); yield break; }
            string output = Path.GetFullPath(args[option+1]);
            Directory.CreateDirectory(output);
            var scenario = Exercise(output);
            while (true)
            {
                bool more;
                try { more = scenario.MoveNext(); }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    File.WriteAllText(Path.Combine(output,"result.txt"),"FAIL: "+e.GetBaseException().Message);
                    Application.Quit(1);
                    yield break;
                }
                if (!more) break;
                yield return scenario.Current;
            }
            Debug.Log("SURVIVAL_PLAYER_PASS");
            File.WriteAllText(Path.Combine(output,"result.txt"),
                "PASS: randomized angle orders with and without vest, game menu, two paired rounds and simultaneous retained spawns, single-hit body/head, blood spray, grounded fall, spatial approach/hit/death/fall sounds, death and time limit, emitted/paired annulus wave CSV, camera/round log, return to experiment lobby, editable wave count range and matched zombie spawns, custom angle/health/ammo/limit, visible lobby fields, isolated CSV buttons, arena-only art, right ammo HUD, delayed damage bar, and recorded AKM shot.");
            Application.Quit(0);
        }

        IEnumerator Exercise(string output)
        {
            var owner = GetComponent<ExperimentPlatform>();
            var ui = GetComponent<UIDocument>().rootVisualElement;
            owner.DataRootOverride = Path.Combine(output,"data");
            var tenTrialSettings = new SurvivalSettings { limit=5, firstWave=3, comparisonCount=10, angle=45, haptics=true };
            var tenRecord = new SurvivalRecording(Path.Combine(output,"order-check"), "TEN_TRIALS", tenTrialSettings, false, "test");
            var tenMetadata = JsonUtility.FromJson<OrderMetadata>(File.ReadAllText(Path.Combine(tenRecord.Folder,"session.json")));
            Check(tenRecord.Rounds.Length == 20 && tenRecord.PairCount == 10 && tenMetadata.comparison_count == 10
                && tenMetadata.pair_order.Length == 10
                && tenMetadata.pair_order.Count(p => p == "A") == 5
                && tenMetadata.pair_order.Count(p => p == "B") == 5
                && tenMetadata.angle_order_deg.SequenceEqual(tenRecord.Rounds.Select(r => r.Angle)),
                "Ten comparison trials produce 5 A and 5 B pairs in random order (20 rounds total).");

            var orderSettings = new SurvivalSettings { limit=5, firstWave=3, comparisonCount=2, haptics=false };
            foreach (bool haptics in new[] { false, true })
            {
                orderSettings.haptics = haptics;
                var observed = new System.Collections.Generic.HashSet<string>();
                for (int i=0; i<16; i++)
                {
                    var record = new SurvivalRecording(Path.Combine(output,"order-check"), "ORDER_TEST", orderSettings, false, "test");
                    var pairs = record.Rounds.Where(r => r.PairRound == 1).Select(r => r.PairOrder).ToArray();
                    observed.Add(string.Concat(pairs));
                    Check(record.Rounds.Length == 4 && pairs.Count(p => p == "A") == 1 && pairs.Count(p => p == "B") == 1,
                        "Each 2-trial comparison contains exactly one A and one B pair.");
                    var metadata = JsonUtility.FromJson<OrderMetadata>(File.ReadAllText(Path.Combine(record.Folder,"session.json")));
                    Check(metadata.angle_order_deg.SequenceEqual(record.Rounds.Select(round=>round.Angle)),
                        "The saved metadata contains the actual angle order.");
                }
                Check(observed.SetEquals(new[] {"AB","BA"}),
                    "Both AB and BA pair sequences occur with or without haptics.");
            }
            var experimentId = ui.Q<TextField>("participantName");
            var experimentInput = experimentId.Q(className:"unity-base-field__input");
            var foreground = FieldText(experimentInput).resolvedStyle.color;
            var background = experimentInput.resolvedStyle.backgroundColor;
            yield return Click(ui.Q<Button>("openSurvivalMode"));
            yield return new WaitForSecondsRealtime(.25f);
            if (!Application.isBatchMode)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"game-lobby.png"));
                yield return new WaitForEndOfFrame();
                yield return null;
            }
            Check(ui.Q("survivalSetup").resolvedStyle.display == DisplayStyle.Flex,"Game setup opens.");
            Check(ui.Q<ScrollView>(className:"lobby-content").resolvedStyle.display==DisplayStyle.None,
                "The experiment form is hidden in game mode.");
            Check(ui.Q<Button>("openLobbyCsvFolder").resolvedStyle.display==DisplayStyle.None &&
                ui.Q<Button>("openSurvivalCsvFolder").resolvedStyle.display==DisplayStyle.Flex,"The lobby points to the game CSV folder.");
            foreach (string name in new[] {"survivalParticipant","survivalCandidate","survivalRoundLimit","survivalPulseSeconds","survivalMode","survivalComparisonCount","survivalMinZombieCount","survivalMaxZombieCount"})
                CheckField(ui.Q(name),foreground,background);
            var gameStart = ui.Q<Button>("startSurvivalComparison");
            Check(gameStart.worldBound.yMax <= ui.worldBound.yMax && gameStart.worldBound.height >= 40,"The fixed start button is visible.");
            ui.Q<TextField>("survivalParticipant").value = "SURVIVAL_UI_CHECK";
            ui.Q<TextField>("survivalParticipant").Focus();
            yield return null;
            var focus = ui.panel.focusController.focusedElement as VisualElement;
            Check(focus == ui.Q("survivalParticipant") || (focus != null && ui.Q("survivalParticipant").Contains(focus)),
                "Game participant field accepts focus.");
            if (!Application.isBatchMode)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"game-lobby.png"));
                yield return new WaitForEndOfFrame();
                yield return null;
            }
            ui.Q<Foldout>("survivalSpawnSettings").value = true;
            var scroll = ui.Q<ScrollView>("survivalSetup");
            yield return null;
            scroll.ScrollTo(ui.Q("survivalSpawnSeed"));
            yield return new WaitForSecondsRealtime(.15f);
            CheckField(ui.Q("survivalSpawnSeed"),foreground,background);
            Check(ui.Q<IntegerField>("survivalMinZombieCount").value==2 && ui.Q<IntegerField>("survivalMaxZombieCount").value==4
                && ui.Q<DropdownField>("survivalMode").choices.Count==2, "The lobby uses a wave count range.");
            ui.Q<IntegerField>("survivalSpawnSeed").value = 42906;
            ui.Q<Foldout>("survivalSpawnSettings").value = false;
            ui.Q<Toggle>("survivalHaptics").value = false;
            ui.Q<IntegerField>("survivalCandidate").value = 180;
            yield return Click(ui.Q<Button>("startSurvivalComparison"));
            var mission = GetComponent<MissionDemo>();
            Check(mission && mission.IsSurvival && !mission.IsMainExperiment && !mission.Physical,"Only survival starts.");
            double now = 101;
            mission.Clock = () => now;
            yield return null;
            yield return null;
            Check(mission.HasWorld && mission.IsPaused,"Initial round is ready before the clock starts.");
            var shot = typeof(MissionDemo).GetField("shotClip", BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(mission) as AudioClip;
            Check(shot && shot.name == "akm-fire" && shot.length >= .45f && shot.length <= .65f && shot.frequency == 48000,
                "The packaged game mode uses the edited AKM recording.");
            Check(Path.GetDirectoryName(mission.SurvivalFolder) == Path.Combine(owner.DataRootOverride,"GAME_MODE"),"Game data is separate.");
            var step = typeof(MissionDemo).GetMethod("TickSurvival",BindingFlags.Instance|BindingFlags.NonPublic);
            string folder = mission.SurvivalFolder;
            yield return Click(ui.Q<Button>("playSurvivalRound"));
            Check(!mission.IsPaused && mission.SurvivalRoundCount==4 && mission.SurvivalPairCount==2,
                "Default balanced comparison runs 2 pairs (1 A + 1 B, 4 rounds total).");
            yield return new WaitForSecondsRealtime(.12f);
            var yard = GameObject.Find("Abandoned quarantine yard");
            Check(yard && yard.GetComponentsInChildren<MeshRenderer>().Length>100 && yard.GetComponentsInChildren<Collider>().Length==1,
                "The quarantine yard dresses the background without adding obstructions.");
            var weaponHud = ui.Q("survivalWeaponHud");
            var ammo = ui.Q<Label>("survivalAmmo");
            var fill = ui.Q("survivalHealthFill");
            var trail = ui.Q("survivalHealthTrail");
            Check(weaponHud.worldBound.xMin>ui.worldBound.center.x && ammo.text=="30  /  30",
                "Configured magazine is visible in the right-hand weapon HUD.");
            Check(fill.resolvedStyle.backgroundColor.r>fill.resolvedStyle.backgroundColor.g*3,
                "The active health bar is red.");
            if (!Application.isBatchMode)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"survival-arena.png"));
                yield return new WaitForEndOfFrame();
                yield return null;
            }
            now+=3.01;
            step.Invoke(mission,new object[]{0f});
            var spawned = FindObjectsByType<ZombieVisual>(FindObjectsSortMode.None);
            var firstRound = mission.survival.Threats.ToArray();
            Check(spawned.Length==4 && firstRound.Length==4 && mission.survival.Cues.Count==0,
                "All four zombies appear simultaneously without firing haptics before attacking.");
            var plannedWaves = File.ReadAllLines(Path.Combine(folder,"planned_waves.csv")).Skip(1)
                .Select(line => line.Split(',')).Where(row => row[2]=="1" && row[5]=="1").ToArray();
            var distances = spawned.Select(z => new Vector2(z.transform.position.x,z.transform.position.z).magnitude).OrderBy(x=>x).ToArray();
            Check(distances.All(radius => radius>12 && radius<24),
                "All real zombies spawn within the configured annulus.");
            var plannedDistances = plannedWaves.Where(row=>bool.Parse(row[12]))
                .Select(row=>double.Parse(row[9], System.Globalization.CultureInfo.InvariantCulture)).OrderBy(radius=>radius).ToArray();
            Check(distances.Zip(plannedDistances,(actual,planned)=>Math.Abs(actual-planned)<.001).All(matches=>matches)
                && distances.Length==plannedDistances.Length, "The real distances match the planned CSV.");
            var initialPositions = spawned.ToDictionary(z => z, z => new Vector2(z.transform.position.x, z.transform.position.z));
            for (int i=0;i<18;i++) { now+=.05; step.Invoke(mission,new object[]{.05f}); }
            Check(spawned.All(z => Vector2.Distance(new Vector2(z.transform.position.x, z.transform.position.z), initialPositions[z]) < .001f),
                "Stationary zombies stay at their exact spawn positions after emerging.");
            var target = FindObjectsByType<ZombieVisual>(FindObjectsSortMode.None).OrderBy(z=>z.transform.position.sqrMagnitude).First();
            var voice = target.transform.Find("Zombie voice").GetComponent<AudioSource>();
            var steps = target.transform.Find("Zombie ground audio").GetComponent<AudioSource>();
            var attackAudio = target.transform.Find("Zombie attack audio").GetComponent<AudioSource>();
            Check(voice.clip && voice.clip.name=="approach-growl" && voice.isPlaying && !steps.isPlaying,
                "A stationary zombie growls without playing footsteps.");
            Check(voice.spatialBlend==1 && steps.spatialBlend==1 && attackAudio.spatialBlend==1
                && voice.rolloffMode==AudioRolloffMode.Linear && attackAudio.rolloffMode==AudioRolloffMode.Linear
                && voice.minDistance<voice.maxDistance && voice.clip.channels==1,
                "Voice, ground, and attack audio use positional sources with distance rolloff and mono voice.");
            now+=.12;
            step.Invoke(mission,new object[]{.12f});
            var firstCue = mission.survival.Cues.Single();
            Check(attackAudio.clip && attackAudio.clip.name=="projectile-attack" && attackAudio.isPlaying && attackAudio.clip.channels==1,
                "Attacking plays a directional mono spatial sound from the enemy position.");
            float targetYaw = Mathf.Atan2(target.transform.position.x, target.transform.position.z) * Mathf.Rad2Deg;
            typeof(MissionDemo).GetField("yaw", BindingFlags.Instance|BindingFlags.NonPublic)?.SetValue(mission, targetYaw);
            var bodyHit = target.GetComponent<CapsuleCollider>();
            var hitboxes = target.GetComponentsInChildren<Collider>();
            Check(hitboxes.Length==14 && hitboxes.All(c=>c.enabled), "Head, torso, arms, hands, legs and feet have active hitboxes.");
            Vector3 standingHead = target.HeadPosition;
            Vector3 bodyDirection = bodyHit.transform.TransformPoint(bodyHit.center) - transform.position;
            Physics.SyncTransforms();
            Check(Physics.Raycast(transform.position,bodyDirection,out var bodyRay,90,~(1<<30),QueryTriggerInteraction.Ignore)
                && bodyRay.collider==bodyHit, "The test fires directly at the torso.");
            Check(mission.Fire(bodyDirection), "A body shot hits a live zombie.");
            Check(mission.SurvivalKills==1 && target.IsDead && hitboxes.All(c=>!c.enabled),
                "One body hit kills and immediately disables every hitbox.");
            Check(voice.clip.name=="bullet-hit" && voice.isPlaying && !steps.isPlaying,
                "The shot replaces the approach sounds with a hit effect.");
            mission.SetPaused(true);
            Check(mission.IsPaused && !voice.isPlaying, "Pausing the game also pauses zombie sounds.");
            mission.SetPaused(false);
            var spray = GameObject.Find("Zombie blood spray").GetComponent<ParticleSystem>();
            Check(spray.particleCount>0 && Vector3.Distance(spray.transform.position,bodyRay.point)<.08f &&
                ui.Q("survivalKillMarker")==null, "Red particles are emitted at the actual hit without a kill cross.");
            if (!Application.isBatchMode)
            {
                yield return new WaitForSecondsRealtime(.09f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"survival-blood.png"));
                yield return new WaitForEndOfFrame();
                yield return null;
            }
            now+=.62;
            step.Invoke(mission,new object[]{.62f});
            yield return null;
            Check(voice.clip.name=="death-voice" && steps.clip.name=="body-fall"
                && voice.isPlaying && steps.isPlaying && steps.clip.channels==1, "Death voice and mono floor thud play as the body settles.");
            Vector3 fallenHead = target.HeadPosition;
            Check(fallenHead.y<standingHead.y-.65f && Vector3.Dot(fallenHead-standingHead,target.transform.forward)<-.65f,
                $"The zombie falls backward (standing {standingHead}, fallen {fallenHead}).");
            var corpseSkin = target.GetComponentInChildren<SkinnedMeshRenderer>();
            var corpsePose = new Mesh();
            corpseSkin.BakeMesh(corpsePose, useScale: true);
            float floorClearance = corpsePose.vertices.Min(vertex => corpseSkin.transform.TransformPoint(vertex).y);
            Destroy(corpsePose);
            float pelvisHeight = target.GetComponentsInChildren<Transform>().Single(t=>t.name=="Bip01 Pelvis").position.y;
            Check(floorClearance>=-.005f && floorClearance<=.015f && pelvisHeight<.28f,
                $"The corpse rests on the floor (skin {floorClearance:F3} m, pelvis {pelvisHeight:F3} m).");
            if (!Application.isBatchMode)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"survival-corpse.png"));
                yield return new WaitForEndOfFrame();
                yield return null;
            }
            now+=.4;
            step.Invoke(mission,new object[]{.4f});
            Check(Vector3.Distance(fallenHead,target.HeadPosition)<.001f, "The corpse holds its final pose.");
            Check(ammo.text=="29  /  30" && mission.Reload(),"One shot updates displayed ammo.");
            now+=.5;
            yield return null;
            var reloadBar = ui.Q("survivalReloadBar");
            Check(reloadBar.resolvedStyle.display == DisplayStyle.Flex && reloadBar.style.width.value.value > 10,
                "The right HUD shows actual reload progress.");
            now+=1.3;
            mission.StepWeapon(0);
            yield return null;
            Check(ammo.text=="30  /  30","Displayed ammo refills at reload completion.");

            bool checkedTrail = false, sawProjectile = false;
            for (int i=0;i<700 && !mission.SurvivalBetweenRounds;i++)
            {
                now+=.05;
                step.Invoke(mission,new object[]{.05f});
                if (!sawProjectile)
                {
                    var projectile = GameObject.Find("Zombie projectile");
                    if (projectile)
                    {
                        Check(projectile.GetComponentsInChildren<Collider>().Length == 0,
                            "Zombie projectiles carry no colliders so they never block player shots.");
                        sawProjectile = true;
                    }
                }
                if (!checkedTrail && mission.SurvivalHealth>0 && mission.SurvivalHealth<100)
                {
                    yield return new WaitForSecondsRealtime(.12f);
                    Check(fill.style.width.value.value < trail.style.width.value.value && trail.style.width.value.value>=99,
                        "On a real hit, the active bar moves ahead of the delayed layer.");
                    if (!Application.isBatchMode)
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(output,"survival-damage.png"));
                        yield return new WaitForEndOfFrame();
                        yield return null;
                    }
                    mission.SetPaused(true);
                    double trailDeadline = Time.realtimeSinceStartupAsDouble + 2.5;
                    while (Mathf.Abs(fill.style.width.value.value-trail.style.width.value.value) >= .1f &&
                           Time.realtimeSinceStartupAsDouble < trailDeadline)
                        yield return null;
                    Check(Mathf.Abs(fill.style.width.value.value-trail.style.width.value.value) < .1f,
                        "The delayed layer catches up with current health.");
                    mission.SetPaused(false);
                    checkedTrail = true;
                }
            }
            Check(sawProjectile, "Stationary zombies fire visible projectiles toward the center.");
            Check(mission.survival.Cues.Any(c => c.Round == 1 && c.CandidateCount == 3),
                "Subsequent attack haptics reflect only the surviving attackers.");
            Check(checkedTrail,"A live damage event was verified.");
            Check(mission.SurvivalBetweenRounds && mission.SurvivalHealth==0 && mission.SurvivalSeconds<180,"Unstopped projectiles cause first death.");
            Check(mission.StartNextSurvivalRound() && mission.SurvivalHealth==100 && mission.SurvivalKills==0,"Next round has a fresh player.");
            now+=3.01;
            step.Invoke(mission,new object[]{0f});
            var secondRound = mission.survival.Threats.Where(t=>t.Round==2).ToArray();
            Check(secondRound.Length==4 && FindObjectsByType<ZombieVisual>(FindObjectsSortMode.None).Length==4
                && mission.survival.Cues.Count(c=>c.Round==2)==0
                && firstRound.Select(t=>(t.Id,t.X,t.Z,t.Scheduled)).SequenceEqual(secondRound.Select(t=>(t.Id,t.X,t.Z,t.Scheduled))),
                "Both rounds spawn the same four zombies at the same positions and scheduled times.");
            now+=1.01;
            step.Invoke(mission,new object[]{.05f});
            var secondCue = mission.survival.Cues.Single(c=>c.Round==2);
            Check(firstCue.CandidateCount==4 && secondCue.CandidateCount==4
                && (mission.survival.Rounds[0].Angle==0 ? firstCue.Count==4 && secondCue.Count<4 : secondCue.Count==4 && firstCue.Count<4),
                "Suppression angle is applied to the attack haptic targets.");
            Check(firstCue.RequestedIds.Split('|').SequenceEqual(firstRound.Where(t=>!t.HapticSuppressed).Select(t=>t.Id))
                && secondCue.RequestedIds.Split('|').SequenceEqual(secondRound.Where(t=>!t.HapticSuppressed).Select(t=>t.Id)),
                "The attack haptic cue matches the per-zombie suppression flags.");
            now+=1.5;
            step.Invoke(mission,new object[]{0f});
            Check(mission.survival.Threats.Count(t=>t.Round==2)==4,"No deferred spawn within the same wave.");
            now+=180;
            step.Invoke(mission,new object[]{0f});
            Check(mission.SurvivalBetweenRounds && mission.SurvivalSeconds==180 && mission.CanStartSurvivalRound,
                "Pair 1 finishes after 2 rounds and advances to Pair 2.");
            Check(mission.StartNextSurvivalRound() && mission.SurvivalPairNumber==2 && mission.SurvivalRoundNumber==3,
                "Round 3 starts Pair 2.");
            now+=3.01; step.Invoke(mission,new object[]{0f});
            var round3 = mission.survival.Threats.Where(t=>t.Round==3).ToArray();
            Check(round3.Length >= 2 && !firstRound.Select(t=>(t.X,t.Z)).SequenceEqual(round3.Select(t=>(t.X,t.Z))),
                "Pair 2 uses a fresh spawn layout distinct from Pair 1.");
            now+=180; step.Invoke(mission,new object[]{0f});
            Check(mission.StartNextSurvivalRound() && mission.SurvivalPairNumber==2 && mission.SurvivalRoundNumber==4,
                "Round 4 starts the second round of Pair 2.");
            now+=3.01; step.Invoke(mission,new object[]{0f});
            var round4 = mission.survival.Threats.Where(t=>t.Round==4).ToArray();
            Check(round3.Select(t=>(t.Id,t.X,t.Z,t.Scheduled)).SequenceEqual(round4.Select(t=>(t.Id,t.X,t.Z,t.Scheduled))),
                "Pair 2's two rounds share the exact same wave positions and scheduled times.");
            now+=180; step.Invoke(mission,new object[]{0f});
            Check(mission.SurvivalBetweenRounds && mission.SurvivalSeconds==180 && !mission.CanStartSurvivalRound,
                "The comparison ends after all pairs (4 rounds) complete.");
            var results=File.ReadAllLines(Path.Combine(folder,"rounds.csv"));
            Check(results.Length==5 && results[1].Contains(",death,") && results[2].Contains(",time_limit,")
                && results[3].Contains(",time_limit,") && results[4].Contains(",time_limit,"),
                "Completed rows distinguish death from time cap across all 4 rounds.");
            var waves=File.ReadAllLines(Path.Combine(folder,"planned_waves.csv")).Skip(1).Select(l=>l.Split(',')).ToArray();
            var groups=waves.GroupBy(v=>v[2]).Select(g=>g.Select(v=>string.Join(",",v.Skip(5).Take(7))).ToArray()).ToArray();
            Check(groups.Length==4 && groups[0].SequenceEqual(groups[1]) && groups[2].SequenceEqual(groups[3]),
                "Each pair's two rounds share candidate positions and wave times.");
            string suppressedRound = (mission.survival.Rounds[0].Angle==180 ? 1 : 2).ToString();
            Check(waves.All(row=>bool.Parse(row[12]))
                && waves.Any(row=>row[2]==suppressedRound && row[5]=="1" && bool.Parse(row[13]))
                && waves.GroupBy(row=>row[5]).Select(group=>group.Count()/4).Distinct().Count()>1,
                "The plan records variable counts, all spawns, and the haptic-only suppression.");
            Check(File.ReadAllLines(Path.Combine(folder,"camera.csv")).Count(line=>line.EndsWith(",respawn"))==4,"Four respawns logged.");
            var comparisons = File.ReadAllLines(Path.Combine(folder,"comparison.csv"));
            Check(comparisons.Length==3 && comparisons.Skip(1).Count(l=>l.EndsWith(",A"))==1 && comparisons.Skip(1).Count(l=>l.EndsWith(",B"))==1,
                "Two paired comparisons (one A and one B) exported.");
            mission.Exit();
            yield return null;
            yield return null;
            Check(ui.Q<Button>("startExperiment").resolvedStyle.display!=DisplayStyle.None && !GetComponent<MissionDemo>(),"Returned to the original experiment lobby.");
            yield return Click(ui.Q<Button>("openSurvivalMode"));
            yield return null;
            ui.Q<TextField>("survivalParticipant").value = "SURVIVAL_CUSTOM_CHECK";
            ui.Q<DropdownField>("survivalMode").index = 1;
            ui.Q<IntegerField>("survivalCandidate").value = 40;
            ui.Q<IntegerField>("survivalSpawnSeed").value = 123456;
            ui.Q<FloatField>("survivalRoundLimit").value = 20;
            ui.Q<IntegerField>("survivalMinZombieCount").value = 3;
            ui.Q<IntegerField>("survivalMaxZombieCount").value = 3;
            ui.Q<IntegerField>("survivalPlayerHealth").value = 125;
            ui.Q<IntegerField>("survivalMagazine").value = 17;
            yield return Click(ui.Q<Button>("startSurvivalComparison"));
            mission = GetComponent<MissionDemo>();
            Check(mission && mission.IsSurvival,"Custom settings start a new game.");
            mission.Clock = () => now;
            yield return null;
            Check(mission.StartNextSurvivalRound() && mission.SurvivalRoundCount==1 &&
                mission.SurvivalHealth==125 && mission.Ammo==17,"Custom mode, health and ammo reach gameplay.");
            now+=3.01;step.Invoke(mission,new object[]{0f});
            Check(mission.survival.Cues.Count==0 && mission.survival.Threats.Count==3
                && mission.survival.Threats.All(t=>t.Distance>12 && t.Distance<24)
                && FindObjectsByType<ZombieVisual>(FindObjectsSortMode.None).Length==3,
                "The fixed range spawns all three zombies before attack haptics fire.");
            now+=1.01;step.Invoke(mission,new object[]{.05f});
            var customCue = mission.survival.Cues.Single();
            Check(customCue.CandidateCount==3 && customCue.Count==2,
                "Attack haptics apply the custom suppression angle across the three attackers.");
            var headTarget = FindObjectsByType<ZombieVisual>(FindObjectsSortMode.None).OrderBy(z=>z.transform.position.sqrMagnitude).First();
            Vector3 headDirection = headTarget.HeadPosition - transform.position;
            Physics.SyncTransforms();
            Check(Physics.Raycast(transform.position,headDirection,out var headRay,90,~(1<<30),QueryTriggerInteraction.Ignore)
                && headRay.collider.name=="Zombie head hitbox", "The test fires directly at the head.");
            Check(mission.Fire(headDirection) && mission.SurvivalKills==1 && headTarget.IsDead,
                "A head shot also kills in one hit.");
            now+=20;step.Invoke(mission,new object[]{0f});
            string custom = File.ReadAllText(Path.Combine(mission.SurvivalFolder,"rounds.csv"));
            Check(custom.Contains(",simultaneous,40,") && custom.Contains(",20,"),"Custom angle and time limit are recorded.");
            mission.Exit();
            yield return null;
        }

        static VisualElement FieldText(VisualElement input) => input.Q<TextElement>() ?? input;

        static void CheckField(VisualElement field,Color foreground,Color background)
        {
            var input = field.Q(className:"unity-base-field__input");
            var ink = FieldText(input).resolvedStyle.color;
            var fill = input.resolvedStyle.backgroundColor;
            Check(field.ClassListContains("study-field") && input.worldBound.width>50 && input.worldBound.height>=30,
                field.name+$" displays a usable input area ({input.worldBound.width:F1}×{input.worldBound.height:F1}).");
            Check(ink == foreground && fill == background && ink.grayscale-fill.grayscale>.65f,
                field.name+" uses the same readable text and background as the experiment lobby.");
        }

        static IEnumerator Click(Button button)
        {
            button.Focus();
            yield return null;
            using (var evt=NavigationSubmitEvent.GetPooled()) button.SendEvent(evt);
        }
        static void Check(bool passed,string label) { if (!passed) throw new InvalidOperationException(label); }
    }
}
