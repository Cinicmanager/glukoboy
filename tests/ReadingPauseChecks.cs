using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Bubliklyuk
{
    internal static class ReadingPauseChecks
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        static object Get(object obj, string name) { return obj.GetType().GetField(name, Flags).GetValue(obj); }
        static void Call(object obj, string name, params object[] args) { obj.GetType().GetMethod(name, Flags).Invoke(obj,args); }
        static void Pick(AttackForm form, bool correct)
        {
            ChoiceRound round = (ChoiceRound)Get(form,"choiceRound");
            typeof(ChoiceRound).GetField("availableAt", Flags).SetValue(round,0L);
            Call(form,"TickChoices",0L);
            Call(form,"Choose",(round.CorrectIndex + (correct ? 0 : 1)) % 4);
        }
        internal static void Run(Action<bool,string> check)
        {
            Settings settings = new Settings();
            TaskGenerator gen = new TaskGenerator(settings, new Random(79));
            using (AttackForm form = new AttackForm(settings,gen,10,delegate(Exception ex) { throw ex; }))
            {
                form.TopMost = false;
                Call(form,"NewExercise",gen.NextChoice("story"));
                Stopwatch clock = (Stopwatch)Get(form,"clock");
                foreach (long duration in new long[] {60000,120000,240000,240000})
                {
                    ChoiceRound round = (ChoiceRound)Get(form,"choiceRound");
                    Call(form,"Choose",round.CorrectIndex);
                    check(round.Errors == 0 && !((Control[])Get(form,"choiceButtons"))[0].Enabled,"Immediate clicks ignored");
                    Pick(form,false);
                    check(round.Errors == 1 && (long)Get(form,"replaceChoiceAt") < 0,"First miss has no pause");
                    long before = clock.ElapsedMilliseconds;
                    Pick(form,false);
                    long end = (long)Get(form,"replaceChoiceAt");
                    check(end >= before + duration && end <= clock.ElapsedMilliseconds + duration,"Exact escalation duration");
                    int completed = (int)Get(form,"completed");
                    Call(form,"Choose",round.CorrectIndex);
                    Call(form,"TickChoices",end-1);
                    check(Object.ReferenceEquals(round,Get(form,"choiceRound")) && (int)Get(form,"completed")==completed,"Cannot score or advance in pause");
                    Call(form,"TickChoices",end);
                    check(!Object.ReferenceEquals(round,Get(form,"choiceRound")) && (int)Get(form,"completed")==completed,"Replaced without credit");
                    Pick(form,false);
                    ChoiceRound next = (ChoiceRound)Get(form,"choiceRound");
                    Pick(form,true);
                    check(next.Errors==0 && (int)Get(form,"completed")==completed+1,"Correct answer clears misses only");
                    Call(form,"NewExercise",gen.NextChoice("silly"));
                }
                check(Get(form,"dictationPlayer")==null,"Hidden pause has no real playback");
            }
            using (AttackForm form = new AttackForm(settings,gen,8,delegate(Exception ex) { throw ex; }))
            using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(1024,768))
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
            {
                Call(form,"NewExercise",new Exercise("assemble","Собери слово","ну та ми","минута",false,""));
                Call(form,"SubmitAnswer","минута");
                typeof(AttackForm).GetField("appearanceStarted",Flags).SetValue(form,0L);
                typeof(AttackForm).GetField("stageStarted",Flags).SetValue(form,500L);
                for (long ms=500;ms<1350;ms+=20) Call(form,"DrawSpell",g,ms);
                check((int)Get(form,"completed")==1,"Fast hit overlaps the opening safely");
            }
            foreach (string name in new string[] {"bubli-pause-1.wav","bubli-pause-2.wav","bubli-pause-3.wav","bubli-pause-4.wav","bubli-upgrade.wav"})
            {
                using (Stream stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                using (MemoryStream data=new MemoryStream())
                {
                    stream.CopyTo(data);
                    WinMmWavePlayback.WaveFormat fmt;
                    byte[] pcm=WinMmWavePlayback.ReadPcm(data.ToArray(),out fmt);
                    check(pcm.Length>44100 && pcm.Length<441000 && Array.Exists(pcm,b=>b!=0),"Embedded speech "+name);
                }
            }
            using (Probe probe=new Probe())
            using (DictationPlayer player=new DictationPlayer(delegate(Exception ex){throw ex;},
                n=>new byte[]{(byte)(n=="bubli-upgrade.wav" ? 9 : 1)},probe))
            {
                player.Start("word",true,true);
                check(probe.Played.WaitOne(2000) && probe.First==9,"First dictation introduces the upgraded character");
                player.Stop();
            }
            using (Probe probe=new Probe())
            using (DictationPlayer player=new DictationPlayer(delegate(Exception ex){throw ex;}, n=>new byte[]{1},probe))
            {
                player.SayOnce("line");
                check(probe.Played.WaitOne(2000),"Warning playback started");
                player.Repeat();
                Thread.Sleep(60);
                check(probe.Calls==1,"No automatic or manual repeat of warning");
            }
        }
        private sealed class Probe : IWavePlayback, IDisposable
        {
            internal ManualResetEvent Played=new ManualResetEvent(false);
            internal int Calls, First;
            public void Play(byte[] audio, WaitHandle cancel) { if(Interlocked.Increment(ref Calls)==1) First=audio[0]; Played.Set(); cancel.WaitOne(10); }
            public void Dispose() { Played.Dispose(); }
        }
    }
}
