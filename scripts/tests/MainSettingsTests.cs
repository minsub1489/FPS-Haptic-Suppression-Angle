using System;
using System.Linq;
using System.Collections.Generic;
using GCCD.Dts;
using GCCD.Dts.Recognition;

class MainSettingsTests
{
    static int passed, failed;
    static void Test(string name, Action body) { try { body(); passed++; Console.WriteLine("PASS " + name); } catch(Exception e) { failed++; Console.WriteLine("FAIL " + name + ": " + e.Message); } }
    static void Check(bool ok, string message) { if(!ok) throw new Exception(message); }
    static void Reject(Action action) { try { action(); } catch(ArgumentException) { return; } throw new Exception("expected rejection"); }
    static StudyConfig Config() { return new StudyConfig { experiment_mode="main_study", order_strategy="random_per_session", sound_policy="preserve_existing_fps", angles_are_example_only=false, position_error_mode="horizontal_xz", catch_trials_per_angle=0, threat_trials_per_angle=3, minimum_threats_per_event=4, maximum_threats_per_event=4, enable_haptics=false, haptic_duration_ms=350 }; }
    static void Main()
    {
        Test("main accepts per-session random angle order",()=>Check(Config().Problems().Length==0,string.Join(";",Config().Problems())));
        Test("random order covers all six angles with exactly N events each",()=>{
            foreach(int n in new[]{1,3,17,1000}) {
                var c=Config();c.threat_trials_per_angle=n;var p=StudyPlanner.Build(c,0,"counts"+n);StudyPlanner.Validate(c,p);
                Check(p.assigned_order.OrderBy(a=>a).SequenceEqual(c.angles_deg),"six unique angles");
                Check(p.trials.Length==6*n,"total6N");
                Check(p.trials.GroupBy(t=>t.block_index).All(g=>g.Count()==n),"exactly N events per angle");
                Check(p.trials.All(t=>t.threats.Length==4),"simultaneous source count independent from event count");
            }
        });
        Test("order varies per session with unchanged layout seed and row",()=>{
            var c=Config();var orders=Enumerable.Range(0,60).Select(i=>string.Join(",",StudyPlanner.Build(c,0,"session"+i).assigned_order)).Distinct().Count();
            Check(orders>20,"independent random permutations, not six fixed rows");
        });
        Test("saved session identity reproduces and validates random order",()=>{
            var c=Config();var a=StudyPlanner.Build(c,0,"replay");var b=StudyPlanner.Build(c,5,"replay");
            Check(a.assigned_order.SequenceEqual(b.assigned_order),"random order independent from legacy counter row");StudyPlanner.Validate(c,a);
            a.assigned_order[0]=a.assigned_order[1];Reject(()=>StudyPlanner.Validate(c,a));
        });
        Test("all nonempty subsets run exactly the selected blocks",()=>{
            var all=Config().angles_deg;
            for(int mask=1;mask<64;mask++){
                var c=Config();c.angles_deg=all.Where((a,i)=>(mask & (1<<i))!=0).ToArray();
                var plan=StudyPlanner.Build(c,0,"subset"+mask);StudyPlanner.Validate(c,plan);
                Check(plan.assigned_order.OrderBy(a=>a).SequenceEqual(c.angles_deg),"only selected angles");
                Check(plan.trials.Length==3*c.angles_deg.Length,"selected trial count");
            }
            var empty=Config();empty.angles_deg=new double[0];Reject(()=>StudyPlanner.Build(empty,0,"empty"));
        });
        Test("main plans have no singled-out threat", () => {
            var c = Config();
            var plan = StudyPlanner.Build(c, 0, "equal");
            StudyPlanner.Validate(c, plan);
            Check(plan.trials.All(t => string.IsNullOrEmpty(t.expected_priority_threat_id)
                && t.threats.All(source => !source.is_priority && source.priority_score == 0)),
                "main plans must not select a priority target");
        });
        Test("legacy balanced plans still validate",()=>{
            var c=Config();c.order_strategy="balanced_latin_square";var p=StudyPlanner.Build(c,2,"legacy");StudyPlanner.Validate(c,p);
            Check(p.assigned_order.SequenceEqual(ConditionScheduler.Order(2).Select(x=>(double)x)),"legacy order retained");
        });
        Test("manual-response main accepts full configured100 to5000ms range",()=>{
            foreach(int duration in new[]{100,350,1500,5000}) {var c=Config();c.order_strategy="balanced_latin_square";c.haptic_duration_ms=duration;Check(c.Problems().Length==0,"duration "+duration);}
            foreach(int duration in new[]{99,5001}) {var c=Config();c.haptic_duration_ms=duration;Check(c.Problems().Length>0,"out of range rejected");}
        });
        Test("event count and unknown order strategies are validated",()=>{
            foreach(int n in new[]{0,1001}) {var c=Config();c.threat_trials_per_angle=n;Check(c.Problems().Length>0,"invalid count");}
            var unknown=Config();unknown.order_strategy="unknown";Check(unknown.Problems().Length>0,"invalid order");
        });
        Console.WriteLine("RESULT "+passed+" passed, "+failed+" failed");Environment.ExitCode=failed==0?0:1;
    }
}
