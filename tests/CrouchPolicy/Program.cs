using BotState;
try { Tests.Run();return 0; }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
static class Tests {
record Box(float X0,float X1,float Z0,float Z1,bool Actor=false);
static void Check(bool b,string s){if(!b)throw new Exception(s);Console.WriteLine("PASS "+s);}
static RecoveryHit Sweep(List<Box> boxes,RecoveryPoint a,RecoveryPoint b,float height) {
 float best=1,normal=0;bool startSolid=false,actor=false;
 foreach(var box in boxes){float[] lo={box.X0-16,-1000,box.Z0-height},hi={box.X1+16,1000,box.Z1};float[] start={a.X,a.Y,a.Z},end={b.X,b.Y,b.Z};float enter=0,exit=1,nz=0;bool inside=true,hit=true;
 for(int j=0;j<3;j++){inside &= start[j]>lo[j]+0.001f&&start[j]<hi[j]-0.001f;float d=end[j]-start[j];if(MathF.Abs(d)<0.00001f){if(start[j]<=lo[j]||start[j]>=hi[j])hit=false;continue;}float t0=(lo[j]-start[j])/d,t1=(hi[j]-start[j])/d;float n=d>0?-1:1;if(t0>t1)(t0,t1)=(t1,t0);if(t0>=enter){enter=t0;nz=j==2?n:0;}exit=MathF.Min(exit,t1);if(enter>exit)hit=false;}
 if(inside)return new(0,true,0,box.Actor);if(hit&&enter>=0&&enter<best&&exit>=0){best=enter;normal=nz;actor=box.Actor;}}
 return new(best,startSolid,normal,actor);
}
public static void Run(){
 var floor=new Box(-1000,1000,-1000,0);var desk=new Box(20,70,0,32);var ceiling=new Box(-1000,1000,94,200);
 CrouchJumpPlan? Plan(List<Box> boxes)=>CrouchJumpPolicy.Find(new(0,0,0),new(140,0,0),(a,b,h)=>Sweep(boxes,a,b,h));
 var good=Plan(new(){floor,desk,ceiling});Check(good is {} p&&p.Rise==32&&p.Target.Z==32,"desk plus low ceiling yields a crouch-sized landing on desk");
 var close=CrouchJumpPolicy.Find(new(0,0,0),new(23,0,40),(a,b,h)=>Sweep(new(){floor,desk,ceiling},a,b,h));
 Check(close is {} closePlan&&closePlan.Rise==32,"near raised box goal is evaluated instead of rejected by the old 32-unit gate");
 Check(CrouchJumpPolicy.Find(new(0,0,0),new(23,0,40),(a,b,h)=>Sweep(new(){floor,desk,new(-1000,1000,78,200)},a,b,h)) is null,"near raised goal still cannot bypass crouch headroom checks");
 Check(CrouchJumpPolicy.Find(new(0,0,0),new(1,0,40),(a,b,h)=>Sweep(new(){floor,desk,ceiling},a,b,h)) is null,"nearly coincident raised waypoint does not authorize a jump");
 Check(CrouchJumpPolicy.Find(new(0,0,0),new(23,0,0),(a,b,h)=>Sweep(new(){floor,desk,ceiling},a,b,h)) is null,"flat nearby goal keeps its original reached-goal dead zone");
 Check(Plan(new(){floor,desk,new(-1000,1000,78,200)}) is null,"insufficient crouch headroom rejects jump");
 Check(Plan(new(){floor,new(20,70,0,200)}) is null,"full-height wall never triggers jump");
 Check(Plan(new(){floor}) is null,"clear route never triggers jump");
 Check(Plan(new(){floor,new(20,70,0,32,true)}) is null,"players/hostages/doors are not jump platforms");
 Check(Plan(new(){new(-1000,0,-1000,0),new(20,24,0,32)}) is null,"unsupported landing beyond thin obstruction rejected");
 Check(CrouchJumpPolicy.Find(new(float.NaN,0,0),new(100,0,0),(_,_,_)=>new(1,false,0,false)) is null,"invalid geometry cannot authorize a jump");
 Check(CrouchJumpPolicy.Find(new(0,0,0),new(1,0,0),(_,_,_)=>new(0,false,1,false)) is null,"goal already reached cannot authorize a jump");
 Check(CrouchJumpPolicy.MaxAttempts==3,"per-obstacle retry budget bounded");
 var origin = new RecoveryPoint(0,0,0);
 var goal = new RecoveryPoint(140,0,0);
 RecoveryHit Flat(RecoveryPoint a, RecoveryPoint b, float h) => Sweep(new(){floor},a,b,h);
 foreach (int attempt in Enumerable.Range(0,3))
 {
  float reach = 32 << attempt;
  var walk = CrouchJumpPolicy.FindBackoff(origin,goal,attempt,Flat);
  Check(walk is {} move && move.First.Target.X == -reach && move.Second is {} side &&
   side.Target.X == -reach && MathF.Abs(side.Target.Y) == reach, $"attempt {attempt+1} backs up and sidesteps {reach} units");
 }
 Check(CrouchJumpPolicy.FindBackoff(origin,goal,3,Flat) is null,"three backoffs are followed by alternate routing");
 RecoveryHit LeftWall(RecoveryPoint a, RecoveryPoint b, float h) =>
  b.Y > a.Y ? new(0.25f,false,0,false) : Flat(a,b,h);
 var away = CrouchJumpPolicy.FindBackoff(origin,goal,0,LeftWall);
 Check(away?.Second is {} right && right.Target.Y == -32,"sidestep heads away from the nearer wall");
 RecoveryHit BackWall(RecoveryPoint a, RecoveryPoint b, float h) =>
  b.X < a.X ? new(0.2f,false,0,false) : Flat(a,b,h);
 var sideways = CrouchJumpPolicy.FindBackoff(origin,goal,0,BackWall);
 Check(sideways is {} lateral && lateral.First.Target.X == 0 && lateral.Second is null,
  "sideways movement can work when there is no safe room to back up");
 var shortBack = CrouchJumpPolicy.FindBackoff(origin,goal,1,
  (a,b,h)=>b.X<a.X-40 ? new(40/(a.X-b.X),false,0,false) : Flat(a,b,h));
 Check(shortBack is {} shorter && shorter.First.Target.X == -36,"wall shortens a longer backoff");
 RecoveryHit Unsupported(RecoveryPoint a,RecoveryPoint b,float h) => b.Z<a.Z && (a.X < -8 || MathF.Abs(a.Y)>8)
  ? new(1,false,0,false) : Flat(a,b,h);
 Check(CrouchJumpPolicy.FindBackoff(origin,goal,0,Unsupported) is null,"unsupported terrain rejects both legs");
 RecoveryHit Gap(RecoveryPoint a,RecoveryPoint b,float h) => b.Z<a.Z && a.X < -8 && a.X > -40
  ? new(1,false,0,false) : Flat(a,b,h);
 Check(CrouchJumpPolicy.FindBackoff(origin,goal,1,Gap)?.First.Target.X == 0,
  "support at the far end cannot hide a gap along the backoff");
 Check(CrouchJumpPolicy.FindAlternate(origin,goal,LeftWall) is {} turn && turn.Target.X == 0 && turn.Target.Y == -96,
  "after the third backoff an alternate leads away from the blocked direction");
 Check(CrouchJumpPolicy.FindAlternate(origin,goal,Unsupported) is null,"an unsafe alternate does not move the bot");
 Check(CrouchJumpPolicy.ShouldRecover(origin,goal,4,false,true),"active navigation can recover without a native stuck flag");
 Check(!CrouchJumpPolicy.ShouldRecover(origin,goal,4,false,false),"stationary guarding does not trigger a move on its own");
 Check(!CrouchJumpPolicy.ShouldRecover(origin,new(12,0,0),8,true,true),"a reached waypoint does not trigger backoff");
 Check(!CrouchJumpPolicy.ShouldRecover(origin,goal,2,true,true),"brief stops do not trigger recovery");
 Check(CrouchJumpPolicy.ShouldRecover(new(1915.95f,-315.31f,261.03f),new(1914.07f,-282.65f,264),4,false,true),
  "the recorded upstairs approach qualifies without a map rule");
 Check(!CrouchJumpPolicy.HasLeftBlockage(origin,goal,new(-128,0,0),goal),"backoff distance alone preserves retry stage");
 Check(CrouchJumpPolicy.HasLeftBlockage(origin,goal,new(60,0,0),goal),"progress beyond the blockage resets retry stage");
 var sideStep = away!.Value.Second!.Value;
 Check(CrouchJumpPolicy.LeaseSeconds(sideStep)==1.8f&&CrouchJumpPolicy.LeaseSeconds(good!.Value)==0.9f,
  "walking and jumping remain bounded");
 Check(!CrouchJumpPolicy.IsStalled(0.6f,origin,origin,sideStep),"walking has an acceleration grace period");
 Check(CrouchJumpPolicy.IsStalled(0.8f,origin,origin,sideStep),"zero movement ends an ineffective walk");
 Check(!CrouchJumpPolicy.IsStalled(0.8f,origin,new(0,-16,0),sideStep),"movement toward the target retains the lease");
 Check(CrouchJumpPolicy.IsStalled(0.8f,origin,new(16,0,0),sideStep),"sideways displacement alone does not count as progress");
}
}
