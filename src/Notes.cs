using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace Nox
{
    internal sealed partial class Dock
    {
        readonly DispatcherTimer serviceTimer=new DispatcherTimer(DispatcherPriority.Background) {
            Interval=TimeSpan.FromSeconds(1)
        };
        NoteEntry noteEdit;
        int alertPage=Notes;

        void EditNote(NoteEntry item)
        {
            if(item==null && ToolsData.Notes.Count>=100){Notify("You can keep up to 100 notes.");return;}
            noteEdit=item;Go(NoteEdit);
        }

        FrameworkElement NotesPage()
        {
            var list=Stack(ToolHeading("Notes & reminders",delegate{Go(Quick);}),
                Gap(Row(ActionBtn("New note",delegate{EditNote(null);},MintWell,Mint,"plus"),
                    Gap(ActionBtn("New reminder",delegate{Go(ReminderEdit);},Shade,Ink,"clock"),8)),0,8,0,16));
            if(ToolsData.Reminders.Count>0)
            {
                list.Children.Add(Gap(Label("Reminders",15,Ink,true),0,0,0,8));
                foreach(var entry in ToolsData.Reminders.OrderBy(r=>r.Delivered).ThenBy(r=>r.DueUtcTicks))
                {
                    var item=entry;
                    var detail=Stack(Wrap(item.Text,14,Ink),Label((item.Delivered?"Delivered  ·  ":"")+
                        item.LocalTime().ToString("ddd, MMM d  ·  h:mm tt"),12,item.Delivered?Faint:Mint));
                    list.Children.Add(ToolCard(Pair(detail,Square("close","Dismiss "+item.Text,delegate {
                        ToolsData.Reminders.Remove(item);Save();Go(Notes);
                    }))));
                }
            }
            if(ToolsData.Notes.Count==0)
                list.Children.Add(ToolCard(Wrap("Write a note or enter one checklist item per line.",14)));
            foreach(var entry in ToolsData.Notes.OrderByDescending(n=>n.Pinned))
            {
                var note=entry;
                var edit=Square("edit","Edit "+note.Title,delegate{EditNote(note);});
                var pin=Square("pin",note.Pinned?"Unpin "+note.Title:"Pin "+note.Title,delegate{
                    note.Pinned=!note.Pinned;Save();Go(Notes);
                },note.Pinned?Mint:Faint);
                var card=Stack(Pair(Label(note.Title,15,Ink,true),Row(pin,edit)));
                if(note.Checklist)
                {
                    var lines=NoteLines(note.Text);
                    for(int i=0;i<lines.Length;i++)
                    {
                        int index=i;
                        var tick=new CheckBox {Content=Wrap(lines[i],13,Ink),IsChecked=note.Checked.Contains(index),
                            Foreground=Ink,Margin=new Thickness(0,4,0,4),VerticalContentAlignment=VerticalAlignment.Center};
                        tick.Click+=delegate{
                            if(tick.IsChecked==true && !note.Checked.Contains(index))note.Checked.Add(index);
                            if(tick.IsChecked!=true)note.Checked.Remove(index);
                            Save();
                        };
                        card.Children.Add(tick);
                    }
                }
                else if(!String.IsNullOrWhiteSpace(note.Text))
                    card.Children.Add(Wrap(note.Text,13,Muted));
                list.Children.Add(ToolCard(card));
            }
            return Scroll(list);
        }

        static string[] NoteLines(string text)
        {
            return text.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)
                .Select(line=>line.Trim()).Where(line=>line.Length>0).ToArray();
        }

        FrameworkElement NoteEditor()
        {
            var note=noteEdit;
            var title=Input(note==null?"":note.Title,70);
            var text=Input(note==null?"":note.Text,2500,true);
            var checklist=new CheckBox {Content="Checklist · one item per line",IsChecked=note!=null && note.Checklist,Foreground=Ink};
            var save=ActionBtn("Save note",delegate {
                if(String.IsNullOrWhiteSpace(title.Text)){Notify("Give your note a title.");return;}
                var item=note??new NoteEntry();
                var newLines=NoteLines(text.Text);
                if(checklist.IsChecked==true && newLines.Length>35){Notify("A checklist can hold up to 35 items.");return;}
                if(note!=null && note.Checklist && checklist.IsChecked==true)
                {
                    var oldLines=NoteLines(note.Text);
                    var checkedNames=new List<string>(note.Checked.Where(i=>i>=0 && i<oldLines.Length).Select(i=>oldLines[i]));
                    item.Checked.Clear();
                    for(int i=0;i<newLines.Length;i++)
                        if(checkedNames.Remove(newLines[i]))item.Checked.Add(i);
                }
                else item.Checked.Clear();
                item.Title=title.Text.Trim();item.Text=text.Text.Trim();item.Checklist=checklist.IsChecked==true;
                if(note==null)ToolsData.Notes.Insert(0,item);
                Save();Go(Notes);
            },Mint,Dark,"tick",40);
            var remove=note==null?null:ActionBtn("Delete",delegate{
                Confirm("Delete note?","Remove "+note.Title+" from Nox?",delegate{
                    ToolsData.Notes.Remove(note);Save();Go(Notes);
                });
            },Clear,Pink,"bin",40);
            return Scroll(Stack(ToolHeading(note==null?"New note":"Edit note",delegate{Go(Notes);}),
                Field("Title",title,41),Field("Note",text,194),Gap(checklist,0,13),Gap(Pair(remove??(FrameworkElement)new Border(),save),0,17)));
        }

        FrameworkElement ReminderEditor()
        {
            var title=Input("",140);
            var when=Input("15",32);
            var label=Label("Minutes from now",13,Muted,true);
            var mode=new CheckBox{Content="Use a local date and time",Foreground=Ink};
            mode.Click+=delegate {
                bool absolute=mode.IsChecked==true;
                label.Text=absolute?"Date and time (YYYY-MM-DD HH:mm)":"Minutes from now";
                when.Text=absolute?DateTime.Now.AddHours(1).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture):"15";
            };
            var save=ActionBtn("Set reminder",delegate {
                int minutes;
                DateTime due;
                if(String.IsNullOrWhiteSpace(title.Text)){Notify("Enter what you want to be reminded about.");return;}
                if(mode.IsChecked==true)
                {
                    DateTime local;
                    if(!DateTime.TryParseExact(when.Text.Trim(),"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,
                        DateTimeStyles.None,out local) || TimeZoneInfo.Local.IsInvalidTime(local) || TimeZoneInfo.Local.IsAmbiguousTime(local))
                    {Notify("Enter an unambiguous local date and time in the shown format.");return;}
                    due=local.ToUniversalTime();
                }
                else
                {
                    if(!Int32.TryParse(when.Text,out minutes) || minutes<1 || minutes>525600)
                    {Notify("Enter between one minute and one year.");return;}
                    due=DateTime.UtcNow.AddMinutes(minutes);
                }
                if(AddReminder(title.Text.Trim(),due)){Go(Notes);Notify("Reminder set.");}
            },Mint,Dark,"clock",40);
            AutomationProperties.SetName(when,"Reminder time");
            return Scroll(Stack(ToolHeading("New reminder",delegate{Go(Notes);}),Field("Remind me about",title,40),
                Gap(mode,0,14),Gap(label,0,14,0,6),Box(when,Shade,10,10,Edge),
                Gap(Wrap("Nox shows due reminders while it’s running. Missed reminders appear when it opens again."),0,13),
                Gap(save,0,16)));
        }

        bool AddReminder(string title,DateTime dueUtc)
        {
            if(dueUtc<=DateTime.UtcNow){Notify("Choose a time in the future.");return false;}
            if(ToolsData.Reminders.Count>=75){Notify("Dismiss an old reminder before adding another.");return false;}
            ToolsData.Reminders.Add(new LocalReminder {Text=title,DueUtcTicks=dueUtc.Ticks});
            Save();
            return true;
        }

        void QuickTimer(int minutes)
        {
            if(AddReminder(minutes+"-minute timer",DateTime.UtcNow.AddMinutes(minutes)))
                Notify(minutes+"-minute timer started.");
        }

        void TickTools()
        {
            if(quitting)return;
            var now=DateTime.UtcNow;
            var due=ToolsData.Reminders.Where(r=>!r.Delivered && r.DueUtcTicks<=now.Ticks).OrderBy(r=>r.DueUtcTicks).ToList();
            if(due.Count>0)
            {
                foreach(var reminder in due)reminder.Delivered=true;
                Save();
                if(expanded && page==Notes && !dialog)Go(Notes);
                Alert("Nox reminder",due.Count==1?due[0].Text:
                    due.Count+" reminders are due. Open Notes & reminders to see them.",Notes);
            }
            TickGameSession(now);
        }

        void Alert(string caption,string text,int destination)
        {
            alertPage=destination;
            if(expanded && !dialog && IsVisible)Notify(text);
            else if(tray!=null)tray.ShowBalloonTip(5000,caption,text,Forms.ToolTipIcon.Info);
        }
    }
}
