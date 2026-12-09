using BotStuckDiagnostics;
void Check(bool b,string s){if(!b)throw new Exception(s);Console.WriteLine("PASS "+s);}
var a=new IdleTracker(0,new(0,0,0));for(int i=1;i<15;i++)a.Observe(i,new(0,0,i%2==0?0:60));Check(a.Observe(15,new(0,0,0)).Notice==Notice.First&&a.VerticalSpan==60,"in-place jumping is stationary horizontally");Check(a.Observe(16,new(25,0,0)).Notice==Notice.Resumed,"horizontal progress closes episode");
a=new(0,new(0,0,0));for(int i=1;i<=15;i++)a.Observe(i,new(0,0,0));Check(a.Observe(16,new(0,0,97)).Notice==Notice.Resumed,"large vertical progress closes episode");Check(a.Observe(22,new(0,0,97)).Notice==Notice.None&&a.Started==22,"sampling gaps reset history");a.Observe(21,new(0,0,97));Check(a.Started==21,"clock rollback resets history");

var gaze = new GazeHistory(1);
for (int i = 0; i <= 20; i++)
    gaze.Add(new GazeSample(i / 2f, default, default, 0, 90, null, null, null, false, false, false,
        new GazeProbe(15, true, false, new Point(1, 0, 0))));
var recent = gaze.Recent(10);
Check(recent.Length == 10 && recent[0].Time == 5.5f && recent[^1].Time == 10, "gaze buffer is bounded and chronological");
Check(gaze.Recent(14.5f).Length == 2 && gaze.Recent(15.1f).Length == 0, "expired samples cannot be attached to a later death");
Check(gaze.Recent(5).Length == 0, "future samples are excluded");
using var gazeJson = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(recent));
Check(gazeJson.RootElement[0].GetProperty("Probe").GetProperty("Distance").GetSingle() == 15, "gaze trace data survives serialization");
