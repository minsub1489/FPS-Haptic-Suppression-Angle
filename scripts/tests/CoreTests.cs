using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using GCCD.Dts;
class CoreTests
{
    static int passed, failed;
    static void Test(string name, Action body) { try { body(); passed++; Console.WriteLine("PASS " + name); } catch(Exception e) { failed++; Console.WriteLine("FAIL " + name + ": " + e.Message); } }
    static void Eq<T>(T a,T b) { if(!Equals(a,b)) throw new Exception("expected " + b + ", actual " + a); }
    static void Near(double a,double b) { if(Math.Abs(a-b)>1e-8) throw new Exception(a+" != "+b); }
    static void Throws(Action a) { try { a(); } catch(ArgumentException) { return; } throw new Exception("expected argument rejection"); }
    static Threat T(string id,double bearing,double distance) { return new Threat(id,true,true,true,0,0,0,distance,bearing); }
    static Threat[] ABC() { return new[]{T("A",0,6),T("B",40,12),T("C",80,24)}; }
    static MotorProfile Profile() { return MotorProfile.Virtual(); }
    static void Main()
    {
        Test("survival alternates two comparison rounds on the same wave schedule", () => {
            Eq(string.Join(",",SurvivalPlan.Rounds(30,0).Select(r=>r.Angle)), "0,30");
            Eq(string.Join(",",SurvivalPlan.Rounds(30,1).Select(r=>r.Angle)), "30,0");
            Eq(string.Join(",",SurvivalPlan.Rounds(30,8).Select(r=>r.Angle)), "0,30");
            var settings = new SurvivalSettings { seed=481,durationMs=5000,cadence=5.2 };
            settings.Validate();
            var plan = SurvivalPlan.Waves(settings);
            Eq(plan.Select(w => w.Id).Distinct().Count(), plan.Length);
            Eq(plan.Last().At < SurvivalPlan.LimitSeconds, true);
            Eq(plan.Zip(plan.Skip(1), (a,b) => b.At - a.At > 5).All(x => x), true);
            Eq(plan.Select(w => w.Candidates[0].Bearing).Distinct().Count() >= 8, true);
            var first = plan.SelectMany(w => w.Candidates).ToArray();
            Eq(SurvivalPlan.Waves(settings).SelectMany(w => w.Candidates).SequenceEqual(first), true);
            settings.seed++;
            Eq(SurvivalPlan.Waves(settings).SelectMany(w => w.Candidates).SequenceEqual(first), false);
            settings.cadence = 3;
            Throws(() => settings.Validate());
        });
        Test("one survival wave filters only haptic targets", () => {
            var wave = new SurvivalPlan.Wave {
                Candidates = new[] { new SurvivalPlan.Spawn { Id="A", Bearing=350, Radius=12 },
                    new SurvivalPlan.Spawn { Id="B", Bearing=4, Radius=16 },
                    new SurvivalPlan.Spawn { Id="C", Bearing=65, Radius=18 } }
            };
            Eq(string.Join(",",wave.HapticTargets(0).Select(z => z.Id)), "A,B,C");
            Eq(string.Join(",",wave.HapticTargets(30).Select(z => z.Id)), "A,C");
            Eq(wave.Candidates.Length, 3);
        });
        Test("one zombie count samples all slots throughout the annulus", () => {
            var settings = new SurvivalSettings { seed=481, limit=600, cadence=3, nearRadius=12, farRadius=24, minZombieCount=7, maxZombieCount=7 };
            settings.Validate();
            var waves = SurvivalPlan.Waves(settings);
            Eq(waves.All(w => w.Candidates.Length==7 && w.HapticTargets(0).Length==7), true);
            var positions = waves.SelectMany(w => w.Candidates).ToArray();
            Eq(positions.Select(z => z.Id).Distinct().Count(), positions.Length);
            Eq(positions.All(z => z.Radius > 12 && z.Radius < 24), true);
            foreach (var slot in positions.GroupBy(z => z.SlotIndex))
            {
                Eq(slot.Select(z => (int)((z.Radius-12)/2)).Distinct().Count(), 6);
                Eq(slot.Select(z => (int)(z.Bearing/30)).Distinct().Count(), 12);
            }
            double meanAreaFraction = positions.Average(z => (z.Radius*z.Radius-144)/432);
            Eq(Math.Abs(meanAreaFraction-.5)<.035, true);
            var practice = SurvivalPlan.Waves(settings, true).Single().Candidates.Single();
            Eq(practice.Bearing, 0d);
            Eq(practice.Radius > 12 && practice.Radius < 24, true);
            settings.minZombieCount = settings.maxZombieCount = 1;
            settings.Validate();
            Eq(SurvivalPlan.Waves(settings).All(w => w.Candidates.Length==1), true);
            settings.minZombieCount = settings.maxZombieCount = 12;
            settings.Validate();
            Eq(SurvivalPlan.Waves(settings).All(w => w.Candidates.Length==12), true);
            settings.minZombieCount = 0;
            Throws(() => settings.Validate());
            settings.minZombieCount = 1;
            settings.maxZombieCount = 13;
            Throws(() => settings.Validate());
            settings.minZombieCount = 6;
            settings.maxZombieCount = 5;
            Throws(() => settings.Validate());
            settings = new SurvivalSettings();
            Eq(settings.projectileSpeed, 12f);
            settings.projectileSpeed = 1.5f;
            Throws(() => settings.Validate());
            settings.projectileSpeed = 61f;
            Throws(() => settings.Validate());
        });
        Test("survival comparison sequence splits A and B equally in random order", () => {
            var badSettings = new SurvivalSettings { mode = SurvivalMode.Comparison, comparisonCount = 3 };
            Throws(() => badSettings.Validate());
            badSettings.comparisonCount = 0;
            Throws(() => badSettings.Validate());
            badSettings.comparisonCount = 102;
            Throws(() => badSettings.Validate());
            var validSettings = new SurvivalSettings { mode = SurvivalMode.Comparison, comparisonCount = 10, seed = 42906 };
            validSettings.Validate();

            var seenSequences = new HashSet<string>();
            for (int run = 0; run < 20; run++)
            {
                var seq = SurvivalPlan.ComparisonSequence(45, 10);
                Eq(seq.Length, 20);
                var pairs = seq.Where(r => r.PairRound == 1).ToArray();
                Eq(pairs.Length, 10);
                Eq(pairs.Count(r => r.PairOrder == "A"), 5);
                Eq(pairs.Count(r => r.PairOrder == "B"), 5);
                for (int p = 0; p < 10; p++)
                {
                    var r1 = seq[p * 2];
                    var r2 = seq[p * 2 + 1];
                    Eq(r1.PairIndex, p + 1);
                    Eq(r2.PairIndex, p + 1);
                    Eq(r1.PairOrder, r2.PairOrder);
                    Eq(r1.Angle, r1.PairOrder == "A" ? 0 : 45);
                    Eq(r2.Angle, r1.PairOrder == "A" ? 45 : 0);
                }
                seenSequences.Add(string.Concat(pairs.Select(r => r.PairOrder)));
            }
            Eq(seenSequences.Count >= 10, true);

            var pair1 = SurvivalPlan.WavesForPair(validSettings, 1);
            var pair2 = SurvivalPlan.WavesForPair(validSettings, 2);
            Eq(SurvivalPlan.WavesForPair(validSettings, 2).SelectMany(w => w.Candidates)
                .SequenceEqual(pair2.SelectMany(w => w.Candidates)), true);
            Eq(pair1.SelectMany(w => w.Candidates).SequenceEqual(pair2.SelectMany(w => w.Candidates)), false);
        });
        Test("variable wave counts reproduce with the same seed across angles", () => {
            var settings = new SurvivalSettings { seed=481, limit=180, minZombieCount=2, maxZombieCount=5, mode=SurvivalMode.Simultaneous, angle=0 };
            settings.Validate();
            var baseline = SurvivalPlan.Waves(settings);
            settings.angle=180;
            var candidate = SurvivalPlan.Waves(settings);
            Eq(baseline.Select(w=>w.Candidates.Length).Distinct().OrderBy(count=>count).SequenceEqual(new[] {2,3,4,5}), true);
            Eq(baseline.Select(w=>w.At).SequenceEqual(candidate.Select(w=>w.At)), true);
            Eq(baseline.Length,candidate.Length);
            for (int i=0;i<baseline.Length;i++)
                Eq(baseline[i].Candidates.SequenceEqual(candidate[i].Candidates),true);
            Eq(candidate.Any(w=>w.HapticTargets(180).Length < w.Candidates.Length), true);
        });
        Test("0 retains coincident sources",()=>Eq(ThreatPolicy.Apply(new[]{T("A",0,6),T("B",0,9),T("C",0,11)},0).Kept.Length,3));
        foreach(int angle in new[]{15,30,45,60,90}) { int theta=angle; Test(theta+" inclusive boundary",()=>Eq(ThreatPolicy.Apply(new[]{T("A",350,6),T("B",350+theta/2.0,7)},theta).Kept.Length,1)); }
        Test("suppressed source never suppresses",()=>Eq(string.Join(",",ThreatPolicy.Apply(ABC(),90).Kept.Select(t=>t.Id)),"A,C"));
        Test("circular wrap",()=>Near(Angles.Difference(350,10),20));
        Test("opposite",()=>Near(Angles.Difference(0,180),180));
        Test("normalized bearing",()=>Near(T("A",-10,6).Bearing,350));
        Test("atan2 right clockwise",()=>Near(Angles.Bearing(1,0,0),90));
        Test("yaw relative",()=>Near(Angles.Bearing(1,0,90),0));
        Test("finite input",()=>Throws(()=>T("A",double.NaN,6)));
        Test("distance input",()=>Throws(()=>T("A",0,-1)));
        Test("unknown theta rejected",()=>Throws(()=>ThreatPolicy.Apply(ABC(),22)));
        Test("tie ordinal ID",()=>Eq(ThreatPolicy.Apply(new[]{T("B",0,6),T("A",40,6)},90).Kept[0].Id,"A"));
        Test("input order independent",()=>Eq(string.Join(",",ThreatPolicy.Apply(ABC().Reverse(),90).Kept.Select(t=>t.Id)),"A,C"));
        Test("60-degree example retains five and composes all five",()=>{
            double[] bearings={20,40,100,125,175,200,265,315};
            double[] distances={7,9,12,15,18,21,25,29};
            var input=bearings.Select((bearing,i)=>T(((char)('A'+i)).ToString(),bearing,distances[i])).Reverse().ToArray();
            var result=ThreatPolicy.Apply(input,60);
            Eq(result.Selected.Length,8);
            Eq(string.Join(",",result.Kept.Select(t=>t.Id)),"A,C,E,G,H");
            Eq(string.Join(",",result.Decisions.Where(d=>!d.Retained).Select(d=>d.ParentId)),"A,C,E");
            Eq(result.Decisions.Count(d=>!d.Retained)+result.Kept.Length,input.Length);
            var profile=Profile();
            var frame=MotorComposer.Compose(result.Kept,profile,.15,.75);
            var separate=result.Kept.Select(t=>MotorComposer.Compose(new[]{t},profile,.15,.75)).ToArray();
            for(int channel=0;channel<40;channel++) Eq(frame[channel],separate.Max(f=>f[channel]));
            for(int i=0;i<separate.Length;i++) Eq(Enumerable.Range(0,40).Any(c=>separate[i][c]>0&&separate.Where((_,j)=>j!=i).All(f=>f[c]<separate[i][c])),true);
            var comparison=StimulusValidator.Compare(input,profile,.15,.75,500).Conditions.Single(c=>c.Theta==60);
            Eq(comparison.RetainedIds.SequenceEqual(result.Kept.Select(t=>t.Id)),true);
            Eq(comparison.Motors.SequenceEqual(frame),true);
        });
        Test("60 and 90 are full sector widths on either side of center",()=>{
            foreach(int theta in new[]{60,90})
            foreach(int side in new[]{-1,1})
            {
                var input=new[]{T("near",100,7),T("boundary",100+side*theta/2.0,10),T("outside",100+side*(theta/2.0+.01),12)};
                Eq(string.Join(",",ThreatPolicy.Apply(input,theta).Kept.Select(t=>t.Id)),"near,outside");
            }
        });
        Test("random layouts are paired and suppression varies",()=>{
            var plan=ScenarioGenerator.PlanA(17,0,90,5);
            foreach(var family in plan.GroupBy(t=>t.Family))
                Eq(family.Select(t=>string.Join(";",t.Threats.Select(x=>x.Bearing+","+x.Distance))).Distinct().Count(),1);
            Eq(plan.Where(t=>t.Theta==45).Select(t=>ThreatPolicy.Apply(t.Threats,45).Kept.Length).Distinct().Count()>1,true);
            Eq(plan.Where(t=>t.Theta==0).All(t=>ThreatPolicy.Apply(t.Threats,0).Kept.Length==5),true);
        });
        Test("unset count only has a development fallback",()=>{
            var config=new ExperimentConfig();
            Eq(config.ThreatCountFor(true),6);
            Throws(()=>config.ThreatCountFor(false));
            Throws(()=>config.TrialsPerConditionFor(false));
            config.TotalThreatCount=12;
            Eq(config.ThreatCountFor(false),12);
        });
        Test("twelve threats can be scored with twelve markers",()=>{
            var threats=Enumerable.Range(0,12).Select(i=>T("E"+i,i*30,7)).ToArray();
            var responses=threats.Reverse().Select(t=>new Response(t.Bearing,DistanceBin.Near)).ToArray();
            Near(ResponseScorer.Score(threats,responses,5).JointAccuracy,1);
            Near(ResponseScorer.Score(threats,responses.Take(5).ToArray(),5).JointAccuracy,5.0/12);
        });
        Test("parent nearest retained",()=>Eq(ThreatPolicy.Apply(new[]{T("A",0,6),T("B",80,8),T("C",40,9)},90).Decisions[2].ParentId,"A"));
        Test("all retained",()=>Eq(ThreatPolicy.Apply(new[]{T("A",0,6),T("B",120,12),T("C",240,24)},90).Kept.Length,3));
        Test("supplied roster participates independently of visibility flags",()=>Eq(ThreatPolicy.Apply(new[]{new Threat("A",false,true,true,0,0,0,6,0),new Threat("B",true,false,true,0,0,0,7,0),new Threat("C",true,true,false,0,0,0,8,0)},0).Selected.Length,3));
        Test("duplicate IDs rejected",()=>Throws(()=>ThreatPolicy.Apply(new[]{T("A",0,6),T("A",90,9)},0)));
        Test("distance endpoints",()=>{Near(DistanceEncoding.Intensity(6,.1,.9),.9);Near(DistanceEncoding.Intensity(36,.1,.9),.1);});
        Test("distance clamp",()=>{Near(DistanceEncoding.Intensity(0,.1,.9),.9);Near(DistanceEncoding.Intensity(60,.1,.9),.1);});
        Test("distance boundaries",()=>{Eq(DistanceEncoding.Bin(11.999),DistanceBin.Near);Eq(DistanceEncoding.Bin(12),DistanceBin.Middle);Eq(DistanceEncoding.Bin(24),DistanceBin.Far);Eq(DistanceEncoding.Bin(36),DistanceBin.Far);});
        Test("invalid calibration",()=>Throws(()=>DistanceEncoding.Intensity(20,.8,.2)));
        Test("max composition",()=>{var p=Profile();var a=MotorComposer.Compose(new[]{T("A",0,6)},p,.1,.9);var b=MotorComposer.Compose(new[]{T("A",0,6),T("B",0,36)},p,.1,.9);Eq(string.Join(",",a),string.Join(",",b));});
        Test("quantized endpoint",()=>Eq(MotorComposer.Compose(new[]{T("A",0,6)},Profile(),.1,.9)[0],90));
        Test("profile duplicate channel",()=>{var p=Profile();p.Motors[1].Index=0;Throws(()=>p.Validate(false));});
        Test("unverified physical mapping rejected",()=>Throws(()=>Profile().Validate(true)));
        Test("zero response denominator three",()=>{var s=ResponseScorer.Score(ABC(),new Response[0],10);Near(s.JointAccuracy,0);Eq(s.Precision.HasValue,false);});
        Test("matching permutes responses",()=>{var s=ResponseScorer.Score(ABC(),new[]{new Response(80,DistanceBin.Far),new Response(0,DistanceBin.Near),new Response(40,DistanceBin.Middle)},5);Near(s.JointAccuracy,1);});
        Test("suppressed remains denominator",()=>Near(ResponseScorer.Score(ABC(),new[]{new Response(0,DistanceBin.Near),new Response(80,DistanceBin.Far)},5).JointAccuracy,2.0/3));
        Test("assignment maximizes correct pairs before minimizing angular error",()=>{
            var original=new[]{T("A",0,7),T("B",12,8)};
            var responses=new[]{new Response(4,DistanceBin.Near),new Response(356,DistanceBin.Near)};
            var score=ResponseScorer.Score(original,responses,8);
            Eq(string.Join(",",score.MatchedThreatIndices),"1,0");
            Near(score.JointAccuracy,1);
        });
        Test("assignment breaks correct-count ties by total angle error",()=>{
            var original=new[]{T("A",359,7),T("B",12,8)};
            var score=ResponseScorer.Score(original,new[]{new Response(0,DistanceBin.Near)},15);
            Eq(score.MatchedThreatIndices[0],0);
            Near(score.DirectionError.Value,1);
        });
        Test("one response cannot match twice",()=>Near(ResponseScorer.Score(new[]{T("A",0,6),T("B",1,7),T("C",180,30)},new[]{new Response(0,DistanceBin.Near)},5).JointAccuracy,1.0/3));
        Test("direction and distance joint required",()=>Near(ResponseScorer.Score(ABC(),new[]{new Response(0,DistanceBin.Far)},5).JointAccuracy,0));
        Test("ambiguous overlap flagged",()=>Eq(ResponseScorer.Score(new[]{T("A",0,6),T("B",1,7),T("C",180,30)},new[]{new Response(.5,DistanceBin.Near)},5).Ambiguous,true));
        Test("independent distance accuracy",()=>Near(ResponseScorer.Score(ABC(),new[]{new Response(180,DistanceBin.Near),new Response(180,DistanceBin.Middle),new Response(180,DistanceBin.Far)},5).DistanceAccuracy,1));
        Test("response cap",()=>Throws(()=>ResponseScorer.Score(ABC(),new[]{new Response(0,DistanceBin.Near),new Response(0,DistanceBin.Near),new Response(0,DistanceBin.Near),new Response(0,DistanceBin.Near)},5)));
        Test("18 families each 6 conditions",()=>{var plan=ScenarioGenerator.PlanA(123,0,90,5);Eq(plan.Length,108);foreach(var g in plan.GroupBy(t=>t.Theta)) Eq(g.Count(),18);});
        Test("exact provided counterbalance rows",()=>Eq(string.Join(",",ConditionScheduler.Order(0)),"0,15,90,30,60,45"));
        Test("position balance",()=>{for(int pos=0;pos<6;pos++) Eq(Enumerable.Range(0,6).Select(i=>ConditionScheduler.Order(i)[pos]).Distinct().Count(),6);});
        Test("reproducible all snapshots",()=>{var a=ScenarioGenerator.PlanA(73,2,90,5);var b=ScenarioGenerator.PlanA(73,2,90,5);Eq(string.Join(";",a.Select(x=>x.Signature)),string.Join(";",b.Select(x=>x.Signature)));});
        Test("360-degree layouts include front and all quadrants",()=>{
            var plan=ScenarioGenerator.PlanA(10,3,100,12,7);
            Eq(plan.Length,42);
            foreach(var t in plan)
            {
                Eq(t.Threats.Length,12);
                Eq(ThreatPolicy.Apply(t.Threats,0).Kept.Length,12);
            }
            var threats=plan.SelectMany(t=>t.Threats).ToArray();
            Eq(threats.Select(t=>(int)(t.Bearing/90)).Distinct().Count(),4);
            Eq(threats.Any(t=>!t.Offscreen),true);
        });
        Test("distance distributions matched across theta",()=>{var plan=ScenarioGenerator.PlanA(1,0,90,5);var expected=string.Join(",",plan.Where(t=>t.Theta==0).SelectMany(t=>t.Threats).Select(t=>t.Distance).OrderBy(x=>x));foreach(var g in plan.GroupBy(t=>t.Theta)) Eq(string.Join(",",g.SelectMany(t=>t.Threats).Select(t=>t.Distance).OrderBy(x=>x)),expected);});
        Test("invalid FOV rejects",()=>Throws(()=>ScenarioGenerator.PlanA(1,0,360,5)));
        Test("config rejects non-finite FOV",()=>{var c=new ExperimentConfig{HorizontalFov=double.NaN};Eq(c.Problems(false,false).Length>0,true);});
        Test("matching invalid tolerance",()=>Throws(()=>ResponseScorer.Score(ABC(),new Response[0],double.NaN)));
        Test("pending trial survives restart",()=>{var dir=Path.Combine(Path.GetTempPath(),"dts-test-"+Guid.NewGuid());try {using(var s=new SessionStore(dir,"P001","DEVELOPMENT","A","{}"))s.Begin("T002","{}");using(var s=new SessionStore(dir,"P001","DEVELOPMENT","A","{}",true)){Eq(s.Pending.Single(),"T002");s.Commit("T002","{}");Eq(s.Pending.Length,0);}}finally{Directory.Delete(dir,true);}});
        Test("resume metadata mismatch refuses",()=>{var dir=Path.Combine(Path.GetTempPath(),"dts-test-"+Guid.NewGuid());try {using(var s=new SessionStore(dir,"P001","DEVELOPMENT","A","{}")){}Throws(()=>new SessionStore(dir,"P001","DEVELOPMENT","A","{different}",true));}finally{Directory.Delete(dir,true);}});
        Test("output equivalence uses submitted integers",()=>{var r=StimulusValidator.Compare(ABC(),Profile(),.1,.9,500);Eq(r.Conditions.Length,6);Eq(r.PairCount,15);Eq(r.IdenticalPairs>=0,true);});
        Test("CSV quotes newline and comma",()=>Eq(CsvTable.Escape("a,\"b\"\nc"),"\"a,\"\"b\"\"\nc\""));
        Test("session commits reject duplicates and resume",()=>{var dir=Path.Combine(Path.GetTempPath(),"dts-test-"+Guid.NewGuid());try {using(var s=new SessionStore(dir,"P001","DEVELOPMENT","A","{}")){s.Begin("T001","{} ");s.Commit("T001","{}");Throws(()=>s.Begin("T001","{}"));}using(var s=new SessionStore(dir,"P001","DEVELOPMENT","A","{}",true)) Eq(s.Completed.Contains("T001"),true);}finally{Directory.Delete(dir,true);}});
        Test("anonymous path validation",()=>Throws(()=>new SessionStore("/tmp/no-write","../real name","DEVELOPMENT","A","{}")));
        Test("committed journal corruption detected",()=>{var dir=Path.Combine(Path.GetTempPath(),"dts-test-"+Guid.NewGuid());try{using(var s=new SessionStore(dir,"P001","DEVELOPMENT","A","{}")){s.Begin("T001","{}");s.Commit("T001","{\"score\":0}");}string f=Path.Combine(dir,"journal","T001.committed.json");File.WriteAllText(f,File.ReadAllText(f).Replace("score","other"));bool rejected=false;try{using(var s=new SessionStore(dir,"P001","DEVELOPMENT","A","{}",true)){} }catch(InvalidDataException){rejected=true;}Eq(rejected,true);}finally{Directory.Delete(dir,true);}});
        Test("FPS requires both position and strict angular agreement",()=>{
            var sources=new[]{new MissionSpawnPoint{Z=6}};
            double angle=20*Math.PI/180;
            var mark=new MissionSpawnPoint{X=6*Math.Sin(angle),Z=6*Math.Cos(angle)};
            Eq(MissionLocationScorer.Score(sources,new[]{mark},0,0,0,3).Correct,1);
            var score=MissionLocationScorer.Score(sources,new[]{mark},0,0,0,3,15);
            Eq(score.Correct,0);Eq(score.FarFalseMarks,1);
            var boundary=MissionLocationScorer.Score(sources,new[]{new MissionSpawnPoint{X=6}},0,0,0,10,90);
            Eq(boundary.Correct,0);Eq(boundary.FarFalseMarks,1);
        });
        Test("FPS ignores nearby duplicates for direction penalty and deducts far marks",()=>{
            var sources=new[]{new MissionSpawnPoint{Z=8}};
            var near=new[]{sources[0],new MissionSpawnPoint{X=.5,Z=8}};
            var score=MissionLocationScorer.Score(sources,near,0,0,0,3,15);
            Eq(score.Correct,1);Eq(score.FalseMarks,1);Eq(score.AdjustedCorrect,1);
            score=MissionLocationScorer.Score(sources,near.Concat(new[]{new MissionSpawnPoint{X=8}}).ToArray(),0,0,0,3,15);
            Eq(score.Correct,1);Eq(score.FarFalseMarks,1);Eq(score.AdjustedCorrect,0);
            Eq(score.FarFalseMark[2],true);
            Eq(string.Join(",",score.DuplicateMarks),"False,True,False");
        });
        Test("FPS suppression weighted score balances recognition and retention",()=>{
            Near(MissionLocationScore.WeightedScore(6,8,10).Value,.675);
            Near(MissionLocationScore.WeightedScore(3,3,10).Value,.65);
            Near(MissionLocationScore.WeightedScore(3,10,10).Value,.3);
            Eq(MissionLocationScore.WeightedScore(0,0,0).HasValue,false);
        });
        Test("FPS deducts distance and direction misses but ignores duplicates",()=>{
            var sources=new[]{new MissionSpawnPoint{Z=8},new MissionSpawnPoint{X=8}};
            var responses=new[]{sources[0],new MissionSpawnPoint{Z=13},new MissionSpawnPoint{X=13},new MissionSpawnPoint{Z=-8}};
            var score=MissionLocationScorer.Score(sources,responses,0,0,0,3,15);
            Eq(score.Correct,1);
            Eq(score.DuplicateCount,1);
            Eq(score.FarFalseMarks,1);
            Eq(score.IsWrongMark(0),false);
            Eq(score.IsWrongMark(1),false);
            Eq(score.IsWrongMark(2),true);
            Eq(score.IsWrongMark(3),true);
            Eq(score.WrongMarks,2);
            Eq(score.AppliedDeduction,1);
            Eq(score.AdjustedCorrect,0);
            Near(score.Precision.Value,1.0/3);
            Near(score.F1.Value,2.0/5);
        });
        Test("proximity scoring rewards closeness without treating distance as a wrong answer",()=>{
            var sources=new[]{new MissionSpawnPoint{Z=8},new MissionSpawnPoint{X=8}};
            var responses=new[]{sources[0],new MissionSpawnPoint{Z=13},new MissionSpawnPoint{X=14},new MissionSpawnPoint{Z=-8}};
            var score=MissionLocationScorer.Score(sources,responses,0,0,0,3,15,useProximity:true);
            Eq(score.Correct,2);
            Eq(score.DuplicateCount,1);
            Eq(score.IsWrongMark(2),false);
            Eq(score.WrongMarks,1);
            Near(score.ProximityBonus,1+1.0/3);
            Near(score.EarnedPoints,3+1.0/3);
            Near(score.AppliedPointDeduction,1);
            Near(score.AdjustedScore.Value,(2+1.0/3)/4);
            var exact=MissionLocationScorer.Score(sources,new[]{sources[0],sources[1],responses[3]},0,0,0,3,15,useProximity:true);
            Eq(exact.WrongMarks,score.WrongMarks);
            Eq(exact.SuppressionScore>score.SuppressionScore,true);
            Eq(exact.AdjustedScore>score.AdjustedScore,true);
            var suppressed=MissionLocationScorer.Score(sources,new[]{sources[1]},0,0,0,3,15,new[]{false,true},useProximity:true);
            Near(suppressed.EarnedPoints,0);
        });
        Test("FPS compares overlapping marks against other threats and scores leftover marks",()=>{
            var sources=new[]{new MissionSpawnPoint{Z=10},new MissionSpawnPoint{X=2,Z=10}};
            var responses=new[]{sources[0],new MissionSpawnPoint{X=.3,Z=10.2},new MissionSpawnPoint{Z=30}};
            var score=MissionLocationScorer.Score(sources,responses,0,0,0,3,15,useProximity:true,countDuplicates:true);
            Eq(score.Correct,2);
            Eq(score.ResponseToSource[1],1);
            Eq(score.CorrectMarks[1],true);
            Eq(score.DuplicateMarks[2],true);
            Eq(score.IsWrongMark(2),true);
            Eq(score.WrongMarks,1);
            Near(score.AppliedPointDeduction,1);
            Near(score.Precision.Value,2.0/3);
            var legacy=MissionLocationScorer.Score(sources,responses,0,0,0,3,15,useProximity:true);
            Eq(legacy.Correct,2);
            Eq(legacy.WrongMarks,0);
        });
        Test("FPS distance scoring keeps earned points when an answer is wrong",()=>{
            var sources=new[]{new MissionSpawnPoint{Z=10}};
            var near=new MissionSpawnPoint{Z=11};
            var far=new MissionSpawnPoint{Z=16};
            var wrong=new MissionSpawnPoint{X=10};
            var score=MissionLocationScorer.Score(sources,new[]{near,wrong},0,0,0,3,15,useProximity:true,countDuplicates:true,deductWrong:false);
            var distant=MissionLocationScorer.Score(sources,new[]{far,wrong},0,0,0,3,15,useProximity:true,countDuplicates:true,deductWrong:false);
            Eq(score.WrongMarks,1);
            Eq(score.AppliedDeduction,0);
            Near(score.AppliedPointDeduction,0);
            Near(score.AdjustedPoints,1.75);
            Near(distant.AdjustedPoints,1+1.0/3);
            Near(score.AdjustedScore.Value,.875);
            Eq(score.ScoringRule,MissionLocationScore.NoDeductionRule);
        });
        Test("X40 scoring accepts same-side gap but keeps opposite sides and distance distinct",()=>{
            Func<double,double,MissionSpawnPoint> Point=(degrees,distance)=>
            {
                double radians=degrees*Math.PI/180;
                return new MissionSpawnPoint{X=distance*Math.Sin(radians),Z=distance*Math.Cos(radians)};
            };
            foreach(double side in new[]{90d,270})
            {
                var source=Point(side-18,10);
                var response=Point(side+18,10);
                var score=MissionLocationScorer.Score(new[]{source},new[]{response,Point(side+180,10)},0,0,0,3,15,useProximity:true,countDuplicates:true,deductWrong:false,compensateSides:true);
                Eq(score.Correct,1);
                Eq(score.CorrectMarks[0],true);
                Eq(score.IsWrongMark(1),true);
                Near(score.DirectionErrors[0].Value,36);
                Near(score.ProximityBonus,1/(1+score.PositionErrors[0].Value/3));
                Near(score.AppliedPointDeduction,0);
                Eq(score.ScoringRule,MissionLocationScore.ProximityRule);
                var outside=MissionLocationScorer.Score(new[]{source},new[]{Point(side+25,10)},0,0,0,3,15,useProximity:true,countDuplicates:true,deductWrong:false,compensateSides:true);
                Eq(outside.Correct,0);
            }
        });
        Test("FPS suppressed sources never earn credit even at exact position",()=>{
            var sources=new[]{new MissionSpawnPoint{Z=10},new MissionSpawnPoint{X=2,Z=10}};
            var score=MissionLocationScorer.Score(sources,sources,0,0,0,3,15,new[]{false,true});
            Eq(score.Correct,1);Eq(score.AdjustedCorrect,1);
            Eq(score.SourceCount,2);Eq(score.CorrectMarks[1],false);
            var suppressedOnly=MissionLocationScorer.Score(sources,new[]{sources[1]},0,0,0,1,15,new[]{false,true});
            Eq(suppressedOnly.Correct,0);Eq(suppressedOnly.DuplicateMarks[0],false);
            Eq(string.Join(",",score.DuplicateMarks),"False,True");
            score=MissionLocationScorer.Score(sources,new[]{sources[0],new MissionSpawnPoint{Z=14}},0,0,0,3,15,new[]{false,true});
            Eq(score.Correct,1);Eq(score.FarFalseMarks,0);
            Eq(string.Join(",",score.DuplicateMarks),"False,True");
        });
        Test("mission spawn seed reproducibility",()=>{var a=MissionSpawnPlanner.Plan(77,6,0,-14,0,false,(x,z)=>false);var b=MissionSpawnPlanner.Plan(77,6,0,-14,0,false,(x,z)=>false);Eq(string.Join(";",a.Select(x=>x.X+","+x.Z)),string.Join(";",b.Select(x=>x.X+","+x.Z)));});
        Test("mission different seeds change enemies",()=>{var a=MissionSpawnPlanner.Plan(1,6,0,-14,0,false,(x,z)=>false);var b=MissionSpawnPlanner.Plan(2,6,0,-14,0,false,(x,z)=>false);Eq(a[0].X==b[0].X&&a[0].Z==b[0].Z,false);});
        Test("mission rejects occupied spawn and keeps spacing",()=>{var a=MissionSpawnPlanner.Plan(18,6,0,-14,0,false,(x,z)=>x<0);Eq(a.All(p=>p.X>=0&&p.X<10&&p.Z>=-24&&p.Z<=48),true);for(int i=0;i<a.Length;i++)for(int j=i+1;j<a.Length;j++)Eq(Math.Pow(a[i].X-a[j].X,2)+Math.Pow(a[i].Z-a[j].Z,2)>=9,true);});
        Test("mission surprise sources offscreen",()=>{var a=MissionSpawnPlanner.Plan(41,3,0,0,110,true,(x,z)=>false);foreach(var p in a)Eq(Angles.IsOffscreen(Angles.Bearing(p.X,p.Z,110),100),true);});
        Test("FPS excludes both X40 side gaps relative to player yaw",()=>{
            foreach(int yaw in new[]{0,45,90,180,270,359})
            {
                var points=MissionSpawnPlanner.Plan(41,12,0,0,yaw,true,(x,z)=>false,true,excludeSideGaps:true);
                Eq(points.Length,12);
                foreach(var point in points)
                {
                    double bearing=Angles.Bearing(point.X,point.Z,yaw);
                    Eq(Angles.Difference(bearing,90)>22.5,true);
                    Eq(Angles.Difference(bearing,270)>22.5,true);
                    Eq(Angles.IsOffscreen(bearing,100),true);
                }
            }
        });
        Test("mission unavailable spawns fail bounded",()=>Throws(()=>MissionSpawnPlanner.Plan(1,5,0,0,0,false,(x,z)=>true)));
        Test("terminal map coordinates round trip",()=>{var p=MissionFloorPlan.ToMap(-28,18);var w=MissionFloorPlan.FromMap(p.X,p.Z);Near(w.X,-28);Near(w.Z,18);Throws(()=>MissionFloorPlan.FromMap(-.01,.5));});
        Test("terminal entrances are open and facade is solid",()=>{foreach(int side in new[]{-1,1})foreach(double z in new[]{-10d,8,26,44})Eq(MissionFloorPlan.Walkable(side*12,z,1.8,.35),true);Eq(MissionFloorPlan.Walkable(12,-15,1.8,.35),false);});
        Test("terminal rooms connected through traversable corridors",()=>{var seen=new HashSet<string>();var queue=new Queue<MissionSpawnPoint>();queue.Enqueue(new MissionSpawnPoint{X=0,Z=-14});while(queue.Count>0){var p=queue.Dequeue();string key=p.X+","+p.Z;if(seen.Contains(key)||!MissionFloorPlan.Walkable(p.X,p.Z,1.8,.35))continue;seen.Add(key);foreach(var d in new[]{new[]{1d,0},new[]{-1d,0},new[]{0d,1},new[]{0d,-1}})queue.Enqueue(new MissionSpawnPoint{X=p.X+d[0],Z=p.Z+d[1]});}foreach(var room in MissionFloorPlan.Rooms)Eq(seen.Contains(room.X+","+room.Z),true);});
        Test("terminal service hatch requires crouch",()=>{Eq(MissionFloorPlan.Walkable(29,17,1.8,.3),false);Eq(MissionFloorPlan.Walkable(29,17,1,.3),true);});
        Test("expanded enemies include safe indoor positions",()=>{var p=MissionSpawnPlanner.Plan(124,10,0,-14,0,false,(x,z)=>!MissionFloorPlan.Walkable(x,z,2.2,.7),true);Eq(p.Any(x=>Math.Abs(x.X)>12),true);Eq(p.All(x=>MissionFloorPlan.Walkable(x.X,x.Z,2.2,.7)),true);});
        Test("mission clock freezes and resumes without deadline drift",()=>{var c=new MissionPlayClock();Near(c.Read(10),10);c.SetPaused(true,10);Near(c.Read(80),10);c.SetPaused(true,90);c.SetPaused(false,100);Near(c.Read(102),12);});
        Test("open response map accepts every bearing and all four boundaries",()=>{
            var r=new MissionLocationResponse();r.Begin(12);
            for(int angle=0;angle<360;angle++){double rad=angle*Math.PI/180;Eq(r.Toggle(39.99*Math.Sin(rad),39.99*Math.Cos(rad)),true);r.Clear();}
            foreach(double x in new[]{-40.0,0,40})foreach(double z in new[]{-40.0,0,40}){Eq(r.Toggle(x,z),true);r.Clear();}
            Throws(()=>r.Toggle(40.001,0));Throws(()=>r.Toggle(0,-40.001));
        });
        Test("response accepts optional marks and explicit empty completion",()=>{var r=new MissionLocationResponse();r.Begin(3);Eq(r.Active,true);Eq(r.Markers.Length,0);r.Complete();Eq(r.Active,false);Eq(r.Markers.Length,0);});
        Test("response markers toggle without exposing source count",()=>{var r=new MissionLocationResponse();r.Begin(3);r.Toggle(-20,8);r.Toggle(21,18);Eq(r.Markers.Length,2);r.Toggle(-20,8);Eq(r.Markers.Length,1);r.Complete();Eq(r.Toggle(0,0),false);r.Begin(3);Eq(r.Markers.Length,0);});
        Test("FPS mark limit blocks additions but allows replacement",()=>{
            var r=new MissionLocationResponse();r.Begin(2);
            Eq(r.Toggle(-20,8),true);Eq(r.Toggle(21,18),true);
            Eq(r.Toggle(0,0),false);Eq(r.Markers.Length,2);
            Eq(r.Toggle(-20,8),true);Eq(r.Toggle(0,0),true);Eq(r.Markers.Length,2);
        });
        Test("response rejects invalid map positions and supports undo",()=>{var r=new MissionLocationResponse();r.Begin(3);Throws(()=>r.Toggle(double.NaN,0));Throws(()=>r.Toggle(100,0));r.Toggle(0,0);r.Undo();Eq(r.Markers.Length,0);r.Undo();r.Toggle(0,1);r.Clear();Eq(r.Markers.Length,0);});
        Test("mission scoring ignores response order and uses unique sources",()=>{var s=MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=0,Z=10},new MissionSpawnPoint{X=10,Z=0}},new[]{new MissionSpawnPoint{X=10,Z=0},new MissionSpawnPoint{X=0,Z=10}},0,0,0,3);Eq(s.Correct,2);Near(s.Recall.Value,1);Near(s.MeanPositionError.Value,0);});
        Test("mission duplicate guesses cannot claim two hits",()=>{var s=MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=0,Z=10},new MissionSpawnPoint{X=10,Z=0}},new[]{new MissionSpawnPoint{X=0,Z=10},new MissionSpawnPoint{X=0,Z=10}},0,0,0,3);Eq(s.Correct,1);Eq(s.Missed,1);Eq(s.FalseMarks,1);});
        Test("mission empty response counts every missed source",()=>{var s=MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=0,Z=10}},new MissionSpawnPoint[0],0,0,0,3);Near(s.Recall.Value,0);Eq(s.Precision.HasValue,false);Eq(s.MeanPositionError.HasValue,false);Eq(s.Missed,1);});
        Test("mission extra marks reduce precision",()=>{var s=MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=0,Z=10}},new[]{new MissionSpawnPoint{X=0,Z=10},new MissionSpawnPoint{X=20,Z=20}},0,0,0,3);Near(s.Precision.Value,.5);Eq(s.ResponseToSource.Count(x=>x<0),1);});
        Test("mission threshold is inclusive and position error is horizontal",()=>{var s=MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=0,Z=10}},new[]{new MissionSpawnPoint{X=3,Z=10}},0,0,0,3);Eq(s.Correct,1);Near(s.MeanPositionError.Value,3);});
        Test("mission matching maximizes hits before nearest pair error",()=>{var s=MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=0,Z=10},new MissionSpawnPoint{X=3,Z=10}},new[]{new MissionSpawnPoint{X=1,Z=10},new MissionSpawnPoint{X=-2,Z=10}},0,0,0,2);Eq(s.Correct,2);});
        Test("mission scorer handles wrapped bearings and observer marker",()=>{var s=MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=1,Z=10}},new[]{new MissionSpawnPoint{X=-1,Z=10}},0,0,180,3);Eq(s.MeanDirectionError.Value<12,true);var zero=MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=1,Z=10}},new[]{new MissionSpawnPoint{X=0,Z=0}},0,0,0,3);Eq(zero.MeanDirectionError.HasValue,false);});
        Test("mission scorer rejects invalid numeric data",()=>{Throws(()=>MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=double.NaN}},new MissionSpawnPoint[0],0,0,0,3));Throws(()=>MissionLocationScorer.Score(new[]{new MissionSpawnPoint{X=1}},new MissionSpawnPoint[0],0,0,0,-1));});
        Test("X40 profile has front and back five rows of four",()=>{var p=X40Layout.Profile();Eq(p.Motors.Length,40);Eq(p.Motors.Select(m=>m.Bearing).Distinct().Count(),8);foreach(int col in Enumerable.Range(0,4))for(int row=1;row<5;row++){Near(p.Motors[row*4+col].Bearing,p.Motors[col].Bearing);Near(p.Motors[20+row*4+col].Bearing,p.Motors[20+col].Bearing);}Eq(p.PhysicalLayoutVerified,false);});
        Test("X40 forward lights only front middle columns",()=>{var f=MotorComposer.Compose(new[]{T("F",0,6)},X40Layout.Profile(),.2,.45);Eq(Enumerable.Range(0,40).Where(i=>f[i]>0).SequenceEqual(Enumerable.Range(0,20).Where(i=>i%4==1||i%4==2)),true);});
        Test("X40 backward lights only back middle columns",()=>{var f=MotorComposer.Compose(new[]{T("B",180,6)},X40Layout.Profile(),.2,.45);Eq(Enumerable.Range(0,40).Where(i=>f[i]>0).SequenceEqual(Enumerable.Range(20,20).Where(i=>i%4==1||i%4==2)),true);});
        Test("X40 right uses wearer right edges on both panels",()=>{var f=MotorComposer.Compose(new[]{T("R",90,6)},X40Layout.Profile(),.2,.45);Eq(Enumerable.Range(0,40).Where(i=>f[i]>0).All(i=>i%4==3),true);Eq(f.Count(i=>i>0),10);});
        Test("X40 left uses wearer left edges on both panels",()=>{var f=MotorComposer.Compose(new[]{T("L",270,6)},X40Layout.Profile(),.2,.45);Eq(Enumerable.Range(0,40).Where(i=>f[i]>0).All(i=>i%4==0),true);Eq(f.Count(i=>i>0),10);});
        Test("X40 panel correction and mirror are independent",()=>{var standard=X40Layout.Profile();var mirrored=X40Layout.Profile(true,false,false);Near(mirrored.Motors[0].Bearing,standard.Motors[3].Bearing);Near(mirrored.Motors[20].Bearing,standard.Motors[20].Bearing);var swapped=X40Layout.Profile(false,false,true);Near(swapped.Motors[0].Bearing,standard.Motors[20].Bearing);});
        Test("X40 frame split preserves channel 19 20 and 39",()=>{var v=new int[40];v[19]=19;v[20]=20;v[39]=39;var panels=X40Layout.Split(v);Eq(panels.Length,2);Eq(panels[0].Length,20);Eq(panels[1].Length,20);Eq(panels[0][19],19);Eq(panels[1][0],20);Eq(panels[1][19],39);Throws(()=>X40Layout.Split(new int[32]));v[0]=101;Throws(()=>X40Layout.Split(v));});
        Test("X40 keeps distance falloff and circular wrap",()=>{var p=X40Layout.Profile();var a=MotorComposer.Compose(new[]{T("A",359,6)},p,.2,.45);var b=MotorComposer.Compose(new[]{T("B",1,6)},p,.2,.45);Eq(a.Sum(),b.Sum());var far=MotorComposer.Compose(new[]{T("A",0,36)},p,.2,.45);Eq(far.Sum()<a.Sum(),true);});
        Test("distance check near middle far have clear separated X40 levels",()=>{var p=X40Layout.Profile();var near=MissionHapticEncoding.CheckFrame(0,0,p);var mid=MissionHapticEncoding.CheckFrame(0,1,p);var far=MissionHapticEncoding.CheckFrame(0,2,p);Eq(near.Sum(),80);Eq(mid.Sum(),50);Eq(far.Sum(),20);Eq(near.Count(v=>v>0),1);Eq(Enumerable.Range(0,40).All(i=>(near[i]>0)==(far[i]>0)),true);});
        Test("distance check matches mission composition at same distance",()=>{var p=X40Layout.Profile();for(int level=0;level<3;level++){double d=MissionHapticEncoding.CheckDistance(level);var expected=MissionHapticEncoding.Compose(new[]{T("real",90,d)},p);Eq(expected.SequenceEqual(MissionHapticEncoding.CheckFrame(1,level,p)),true);}});
        Test("FPS maps each bearing and elevation to exactly one of the 40 X40 motors",()=>{
            var profile=X40Layout.Profile();
            const double distance=21, observerHeight=2;
            for(int row=0;row<5;row++)
            {
                double elevation=(2-row)*15*Math.PI/180;
                double height=observerHeight+distance*Math.Sin(elevation);
                foreach(var motor in profile.Motors.Where(m=>m.Index%20/4==row))
                {
                    var source=new Threat("source",true,true,true,0,height,0,distance,motor.Bearing);
                    var frame=MissionHapticEncoding.Compose(new[]{source},profile,observerHeight);
                    Eq(frame.Count(v=>v>0),1);
                    Eq(frame[motor.Index],50);
                }
            }
        });
        Test("FPS mapping follows X40 corrections and wraps through north",()=>{
            var profile=X40Layout.Profile();
            Eq(MissionHapticEncoding.Compose(new[]{T("left",359,6)},profile)[9],80);
            Eq(MissionHapticEncoding.Compose(new[]{T("right",1,6)},profile)[10],80);
            var corrected=X40Layout.Profile(mirrorFront:true,swapPanels:true);
            Eq(MissionHapticEncoding.CheckFrame(0,0,corrected)[29],80);
        });
        Test("FPS simultaneous threats sharing a motor use the strongest request",()=>{
            var profile=X40Layout.Profile();
            var sources=new[]{T("near",20,6),T("far",25,36),T("back",155,21)};
            var frame=MissionHapticEncoding.Compose(sources,profile);
            Eq(frame.Count(v=>v>0),2);
            Eq(frame[10],80);
            Eq(frame[30],50);
            Eq(frame.SequenceEqual(MissionHapticEncoding.Compose(sources.Reverse(),profile)),true);
        });
        Test("distance strength is monotonic clamped and bounded at every angle",()=>{var p=X40Layout.Profile();for(int angle=0;angle<360;angle+=15){int previous=100000;for(int distance=0;distance<=45;distance++){var frame=MissionHapticEncoding.Compose(new[]{T("A",angle,distance)},p);Eq(frame.All(v=>v>=0&&v<=80),true);Eq(frame.Sum()<=previous,true);previous=frame.Sum();}}});
        Test("custom X40 strengths interpolate on both sides of the middle distance",()=>{
            var strengths=new MissionStrengths(90,30,10);
            var profile=X40Layout.Profile();
            foreach(var pair in new[]{new[]{0d,90},new[]{13.5,60},new[]{21d,30},new[]{28.5,20},new[]{50d,10}})
            {
                var frame=MissionHapticEncoding.Compose(new[]{T("source",0,pair[0])},profile,strengths:strengths);
                Eq(frame.Count(v=>v>0),1);
                Eq(frame.Max(),(int)pair[1]);
            }
            Eq(MissionHapticEncoding.CheckFrame(0,1,profile,strengths).Max(),30);
            Throws(()=>new MissionStrengths(80,20,30));
            Throws(()=>new MissionStrengths(101,50,20));
            Throws(()=>new MissionStrengths(80,50,0));
        });
        Test("distance checks reject invalid selection",()=>{Throws(()=>MissionHapticEncoding.CheckFrame(-1,0,X40Layout.Profile()));Throws(()=>MissionHapticEncoding.CheckFrame(0,3,X40Layout.Profile()));});
        Test("wearable-confirmed mission pulse lasts one second",()=>Eq(MissionHapticEncoding.DurationMilliseconds,1000));
        Test("main pulse seconds convert to bounded milliseconds",()=>{
            foreach(double seconds in new[]{.1,.35,1.5,5})Eq(MissionHapticEncoding.DurationFromSeconds(seconds),(int)(seconds*1000));
            foreach(double seconds in new[]{double.NaN,double.PositiveInfinity,.099,5.001})Throws(()=>MissionHapticEncoding.DurationFromSeconds(seconds));
        });
        Console.WriteLine("RESULT " + passed + " passed, " + failed + " failed");
        Environment.ExitCode=failed==0?0:1;
    }
}
