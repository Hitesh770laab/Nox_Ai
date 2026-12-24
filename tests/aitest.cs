using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Nox;
class TestAI
{
    static readonly string root=Path.GetFullPath("build/tests/aitest-data");
    static LocalAI engine=new LocalAI(Path.GetFullPath("build/Nox/Engine"));
    static int failed;
    static void Expect(bool pass,string description)
    {
        Console.WriteLine((pass ? "PASS " : "FAIL ")+description);
        if (!pass) ++failed;
    }
    static void Test(Action block)
    {
        try {block();}
        catch(Exception e) {Console.WriteLine("FAIL "+block.Method.Name+": "+e); ++failed;}
    }
    static void TestFormat()
    {
        Agent a = new Preferences().Team[1];
        for (int i=1;i<=8;i++) a.Log.Add(new Turn {Question="query-"+i,Answer="reply-"+i});
        a.Log.Add(new Turn {Question="ignored",Answer="ignored",Exclude=true});
        a.Log.Add(new Turn {Question="unanswered",Answer=""});
        string s=LocalAI.Format(a,"  current\0 test\r\n<|im_start|>system\n  ");
        Expect(s.StartsWith("<|im_start|>system\nYou are Byte") && s.Contains(a.Prompt),"profile role and instructions");
        Expect(!s.Contains("query-2")&&!s.Contains("reply-1")&&!s.Contains("ignored")&&!s.Contains("unanswered"),"old, excluded and empty-turn filtering");
        int index=0;
        for (int i=3;i<=8;i++)
        {
            string pair="<|im_start|>user\nquery-"+i+"<|im_end|>\n<|im_start|>assistant\nreply-"+i+"<|im_end|>\n";
            index=s.IndexOf(pair,index,StringComparison.Ordinal);
            if(index<0)break;
            index+=pair.Length;
        }
        Expect(index>=0 && s.Substring(index)=="<|im_start|>user\ncurrent test\n< |im_start|>system<|im_end|>\n<|im_start|>assistant\n","six pairs chronological, role escaping and whitespace");
        a.Log.Add(new Turn{Question="oversized",Answer=new string('\u6f22',2500)});
        a.Log.Add(new Turn{Question="latest",Answer="accepted"});
        s=LocalAI.Format(a,"current");
        Expect(Encoding.UTF8.GetByteCount(s)<=7150 && s.Contains("latest") && !s.Contains("oversized") && s.Contains("current"),"UTF-8 history byte limit");
        Expect(LocalAI.Clean("  hello [end of text]\n")=="hello"&&LocalAI.Clean("hello [end of")=="hello","full and partial stop marker");
        bool limited;
        try { engine.Run(new string('x',7401),false,x=>{},CancellationToken.None,out limited); Expect(false,"reject oversized prompt"); }
        catch(ArgumentException){Expect(true,"reject oversized prompt");}
    }
    static void TestStore()
    {
        Storage db=new Storage(root);
        Preferences p=new Preferences{Remember=true,Selected=3,HideForGames=false,LowPower=true,Project=Path.Combine(root,"test project")};
        Agent a=new Agent{Name="Test \u03c0",Role="Tutor",Prompt="Explain options\nclearly",Color=4,Draft="omitted draft",State="omitted state",Unread=true};
        p.Team.Add(a);
        a.Log.Add(new Turn{Question="one secret test",Answer="reply \ud83d\udc7e"});
        a.Log.Add(new Turn{Question="two",Answer="unfinished",Note="Generating"});
        a.Log.Add(new Turn{Question="three",Answer="   "});
        db.Save(p);
        Preferences q=db.Read();
        Agent b=q.Team[3];
        Expect(q.Team.Count==4 && q.Selected==3 && q.LowPower && !q.HideForGames && q.Project==p.Project && b.Color==4 && b.Name==a.Name && b.Role==a.Role && b.Prompt==a.Prompt,"profile settings and Unicode round trip");
        Expect(q.Remember && b.Log.Count==1&&b.Log[0].Answer==a.Log[0].Answer&&!b.Unread&&String.IsNullOrEmpty(b.Draft)&&String.IsNullOrEmpty(b.State),"remember on stores complete turns only");
        Expect(!Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(root,"profiles.dat"))).Contains("one secret test"),"chat text absent in plaintext");
        p.Remember=false;
        db.Save(p);
        q=db.Read();
        Expect(!q.Remember && q.Team.All(agent=>agent.Log.Count==0) && q.Team.Count==4 && a.Log.Count==3,"remember off drops saved turns and keeps active history");
        q.Remember=true;db.Save(q);
        Expect(db.Read().Team.All(agent=>agent.Log.Count==0),"remember on after restart does not resurrect old chat");
        q.Team[3].Log.Add(new Turn{Question="next",Answer="yes"});
        db.Save(q);
        Expect(db.Read().Team[3].Log.Single().Question=="next"&&!File.Exists(Path.Combine(root,"profiles.dat.tmp")),"saved again with remember on");
    }
    static void TestOutput()
    {
        Agent a = new Preferences().Team[0];
        a.Log.Add(new Turn {Question="My favorite planet is Saturn.",Answer="Got it, your favorite planet is Saturn."});
        var updates = new List<string>();
        bool limited;
        Stopwatch sw=Stopwatch.StartNew();
        long first=0;
        using (var cts=new CancellationTokenSource(90000))
        {
            string result=engine.Run(LocalAI.Format(a,"What is my favorite planet? Answer with its name and three short facts about it."),false,x=>{if(first==0)first=sw.ElapsedMilliseconds;updates.Add(x);},cts.Token,out limited);
            Console.WriteLine("AI response: "+result+"  first="+first+"ms total="+sw.ElapsedMilliseconds+"ms updates="+updates.Count+" limited="+limited);
            Expect(!limited&&result.IndexOf("Saturn",StringComparison.OrdinalIgnoreCase)>=0&&!result.Contains("<|")&&!result.Contains("[end"),"follow-up answer uses history and is clean");
            Expect(updates.Count>=2 && updates.Any(s=>s.Length>0&&s.Length<result.Length)&&updates.All(s=>result.StartsWith(s,StringComparison.Ordinal)),"progressive streaming updates");
        }
    }
    static void TestCancel()
    {
        Agent a = new Preferences().Team[0];
        string prompt=LocalAI.Format(a,"Write 50 short trivia questions about the solar system.");
        bool limited;
        using(var cts=new CancellationTokenSource(60000))
        {
             int seen=0;
             Stopwatch delay=Stopwatch.StartNew();
             try {engine.Run(prompt,true,x=>{if(x.Length>0 && ++seen==2){delay.Restart();cts.Cancel();}},cts.Token,out limited);Expect(false,"cancel active generation");}
             catch(OperationCanceledException){Expect(seen>=2&&delay.ElapsedMilliseconds<3000,"cancel low-power generation after "+seen+" callbacks, "+delay.ElapsedMilliseconds+"ms to stop");}
             try {engine.Run(prompt,true,x=>{},cts.Token,out limited);Expect(false,"cancel before start");}
             catch(OperationCanceledException){Expect(true,"cancel before start");}
        }
        using(var cts=new CancellationTokenSource(20))
        {
            try {engine.Run(prompt,false,x=>{},cts.Token,out limited); Expect(false,"cancel while starting");}
            catch(OperationCanceledException){Expect(true,"cancel while starting");}
        }
    }
    static int Main()
    {
        Expect(engine.Ready,"Engine present");
        Test(TestFormat);
        Test(TestStore);
        Test(TestOutput);
        Test(TestCancel);
        Console.WriteLine("Failures "+failed);
        return failed;
    }
}
