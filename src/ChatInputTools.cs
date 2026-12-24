using System;
using System.Collections.Generic;
using System.Linq;
using System.Speech.Recognition;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Nox
{
    internal sealed partial class Dock
    {
        const int ComposerLimit=1800;
        bool readingSelection;
        SpeechRecognitionEngine voice;
        readonly List<string> voiceParts=new List<string>();
        readonly DispatcherTimer voicePoll=new DispatcherTimer(DispatcherPriority.Input) {
            Interval=TimeSpan.FromMilliseconds(45)
        };
        bool voiceByKey,voiceFinishing;
        DateTime voiceStarted,voiceStopped;
        Agent voiceAgent;
        Button micButton,voiceCapture;

        async void AskSelection()
        {
            if(readingSelection){Notify("Nox is still checking that selection.");return;}
            IntPtr foreground=Desktop.GetForegroundWindow();
            IntPtr source=foreground==hwnd?previous:foreground;
            readingSelection=true;
            var read=Task.Run(()=>ReadSelection(source,foreground==hwnd));
            var first=await Task.WhenAny(read,Task.Delay(1500));
            if(quitting)return;
            if(first!=read)
            {
                Open();Notify("This app didn’t share its selection. Copy the text, then choose Paste clipboard to chat.");
                await read;
                readingSelection=false;
                return;
            }
            readingSelection=false;
            string selected=await read;
            if(!CanInterrupt())return;
            if(String.IsNullOrWhiteSpace(selected))
            {
                Open();Notify("No readable selection found. Copy the text, then choose Paste clipboard to chat.");
                return;
            }
            AddContext(selected);
        }

        static string ReadSelection(IntPtr source,bool alreadyInNox)
        {
            if(source==IntPtr.Zero)return null;
            try
            {
                var root=AutomationElement.FromHandle(source);
                if(root==null)return null;
                var element=alreadyInNox?null:AutomationElement.FocusedElement;
                if(element==null || element.Current.ProcessId!=root.Current.ProcessId)
                {
                    element=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.HasKeyboardFocusProperty,true));
                    if(element==null)
                    {
                        object rootPattern;
                        if(root.TryGetCurrentPattern(TextPattern.Pattern,out rootPattern))element=root;
                    }
                }
                for(int i=0;i<10 && element!=null && element.Current.ProcessId==root.Current.ProcessId;i++)
                {
                    if(element.Current.IsPassword)return null;
                    object pattern;
                    if(element.TryGetCurrentPattern(TextPattern.Pattern,out pattern))
                    {
                        var bits=new List<string>();
                        int remaining=ComposerLimit+1;
                        foreach(var selection in ((TextPattern)pattern).GetSelection())
                        {
                            string text=selection.GetText(remaining);
                            if(String.IsNullOrWhiteSpace(text))continue;
                            bits.Add(text.Trim());remaining-=text.Length;
                            if(remaining<=0)break;
                        }
                        if(bits.Count>0)return String.Join("\n",bits);
                    }
                    if(Automation.Compare(element,root))break;
                    element=TreeWalker.RawViewWalker.GetParent(element);
                }
            }
            catch(Exception) {}
            return null;
        }

        void PasteExplicitClipboard()
        {
            try {
                string text=Clipboard.GetText(TextDataFormat.UnicodeText);
                if(String.IsNullOrWhiteSpace(text)){Notify("The clipboard has no text.");return;}
                AddContext(text);
            }
            catch(Exception){Notify("The clipboard is busy. Try again.");}
        }

        void AddContext(string selected)
        {
            Open();Go(Chat);
            AppendToDraft(Current,"Selected text\n"+selected.Trim()+"\n\n",true);
        }

        void AppendToDraft(Agent agent,string text,bool context)
        {
            string workspace=ActiveWorkspaceId;
            string before=agent.GetDraft(workspace);
            string separator=String.IsNullOrWhiteSpace(before)?"":context?"\n\n":" ";
            int room=ComposerLimit-before.Length-separator.Length;
            if(room<=0){Notify("Your draft is full. Shorten it to add more text.");return;}
            bool clipped=text.Length>room;
            if(clipped && room>0 && Char.IsHighSurrogate(text[room-1]))room--;
            string draft=before+separator+(clipped?text.Substring(0,room):text);
            agent.SetDraft(workspace,draft);
            if(page==Chat && Current==agent && input!=null){input.Text=draft;FocusInput();}
            if(clipped)Notify("Only the part that fit was added to your draft.");
            else if(context)Notify("Text added to the draft. Add your question before sending.");
        }

        void SetVoiceKey()
        {
            if(voiceKeyRegistered)Desktop.UnregisterHotKey(hwnd,VoiceKeyId);
            voiceKeyRegistered=ToolsData.SpeechEnabled && hwnd!=IntPtr.Zero && Desktop.RegisterHotKey(hwnd,VoiceKeyId,0x4003,0x56);
            if(!ToolsData.SpeechEnabled)CancelVoice();
        }

        Button VoiceButton()
        {
            micButton=Square("mic",ToolsData.SpeechEnabled?"Hold to dictate":"Enable push-to-talk",null,Lilac,Clear,34);
            var button=micButton;
            button.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(!ToolsData.SpeechEnabled)return;
                e.Handled=true;
                if(!button.CaptureMouse())return;
                voiceCapture=button;
                StartVoice(false);
            };
            button.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
                if(voiceCapture==button){e.Handled=true;FinishVoice();}
            };
            button.LostMouseCapture+=delegate {if(voiceCapture==button)FinishVoice();};
            button.Click+=delegate{
                if(!ToolsData.SpeechEnabled)Go(Config);
                else Notify(voiceKeyRegistered?"Hold this button or Ctrl + Alt + V to dictate.":"Hold this button to dictate.");
            };
            return button;
        }

        void StartVoice(bool byKey)
        {
            if(voice!=null || !ToolsData.SpeechEnabled || quitting)return;
            if(byKey && (!expanded || page!=Chat)){Open();Go(Chat);}
            voiceByKey=byKey;voiceAgent=Current;voiceParts.Clear();voiceFinishing=false;
            SpeechRecognitionEngine engine=null;
            try
            {
                var available=SpeechRecognitionEngine.InstalledRecognizers();
                var culture=System.Globalization.CultureInfo.CurrentUICulture;
                var recognizer=available.FirstOrDefault(a=>a.Culture.Equals(culture))??
                    available.FirstOrDefault(a=>a.Culture.TwoLetterISOLanguageName==culture.TwoLetterISOLanguageName)??available.FirstOrDefault();
                if(recognizer==null){Notify("Install a Windows desktop speech recognition language to use dictation.");ReleaseVoiceCapture();return;}
                engine=new SpeechRecognitionEngine(recognizer);
                engine.LoadGrammar(new DictationGrammar());
                if(!VoiceHeld()){engine.Dispose();ReleaseVoiceCapture();return;}
                engine.SetInputToDefaultAudioDevice();
                engine.SpeechRecognized+=delegate(object sender,SpeechRecognizedEventArgs e){
                    string piece=e.Result.Text;
                    Dispatcher.BeginInvoke(new Action(delegate{
                        if(voice==engine && voiceParts.Sum(s=>s.Length)<ComposerLimit)voiceParts.Add(piece);
                    }));
                };
                engine.RecognizeCompleted+=delegate(object sender,RecognizeCompletedEventArgs e) {
                    Dispatcher.BeginInvoke(new Action(delegate{CompleteVoice(engine,e.Error);}));
                };
                voice=engine;
                voiceStarted=DateTime.UtcNow;
                (micButton??voiceCapture).Background=MintWell;
                VoiceStatus("Listening · release to add to your draft");
                voicePoll.Tick-=WatchVoice;
                voicePoll.Tick+=WatchVoice;
                voicePoll.Start();
                engine.RecognizeAsync(RecognizeMode.Multiple);
            }
            catch(Exception)
            {
                if(voice!=engine && engine!=null)engine.Dispose();
                CancelVoice();
                Notify("Dictation couldn’t start. Check Windows microphone access and speech language.");
            }
        }

        bool VoiceHeld()
        {
            return voiceByKey?Desktop.KeyHeld(0x56) && Desktop.KeyHeld(0x11) && Desktop.KeyHeld(0x12):
                voiceCapture!=null && voiceCapture.IsMouseCaptured && Mouse.LeftButton==MouseButtonState.Pressed;
        }

        void WatchVoice(object sender,EventArgs e)
        {
            if(voice==null){voicePoll.Stop();return;}
            if(!voiceFinishing && (!VoiceHeld() || (DateTime.UtcNow-voiceStarted).TotalSeconds>=30))FinishVoice();
            else if(voiceFinishing && (DateTime.UtcNow-voiceStopped).TotalSeconds>6)
            {
                var partial=String.Join(" ",voiceParts);
                var agent=voiceAgent;
                CancelVoice();
                if(agent!=null && !String.IsNullOrWhiteSpace(partial))AppendToDraft(agent,partial,false);
                else if(expanded)Notify("Dictation didn’t finish. Try again.");
            }
        }

        void FinishVoice()
        {
            if(voice==null || voiceFinishing){ReleaseVoiceCapture();return;}
            voiceFinishing=true;
            voiceStopped=DateTime.UtcNow;
            ReleaseVoiceCapture();
            VoiceStatus("Finishing dictation…");
            try {voice.RecognizeAsyncStop();}
            catch(InvalidOperationException){CompleteVoice(voice,null);}
        }

        void CompleteVoice(SpeechRecognitionEngine owner,Exception error)
        {
            if(voice!=owner || voice==null)return;
            var agent=voiceAgent;
            var text=String.Join(" ",voiceParts).Trim();
            CancelVoice();
            if(error!=null){Notify("Windows couldn’t finish dictation.");return;}
            if(String.IsNullOrWhiteSpace(text)){Notify("No speech was recognized.");return;}
            AppendToDraft(agent,text,false);
        }

        void ReleaseVoiceCapture()
        {
            var captured=voiceCapture;
            voiceCapture=null;
            if(captured!=null && captured.IsMouseCaptured)captured.ReleaseMouseCapture();
        }

        void CancelVoice()
        {
            var engine=voice;
            voice=null;
            voiceAgent=null;
            voiceParts.Clear();
            ReleaseVoiceCapture();
            voicePoll.Stop();
            if(micButton!=null)micButton.Background=Clear;
            VoiceStatus(null);
            if(engine!=null)
            {
                try {engine.RecognizeAsyncCancel();} catch(InvalidOperationException){}
                engine.Dispose();
            }
        }
    }
}
