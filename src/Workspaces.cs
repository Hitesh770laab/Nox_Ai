using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Nox
{
    internal sealed partial class Dock
    {
        string HandoffDraft()
        {
            string draft=Current.GetDraft(ActiveWorkspaceId);
            if(!String.IsNullOrWhiteSpace(draft))return draft;
            var recent=Current.Log.LastOrDefault(t=>t.InWorkspace(ActiveWorkspaceId) && !t.Exclude && t.Note!="Generating");
            return recent==null?"":recent.Question;
        }

        FrameworkElement WorkspacesPage()
        {
            var newButton=ActionBtn("New workspace",delegate{
                if(ToolsData.Workspaces.Count>=30){Notify("You can save up to 30 workspaces.");return;}
                workspaceEdit=null;Go(WorkspaceEdit);
            },MintWell,Mint,"plus");
            var active=ToolsData.Active;
            var list=Stack(ToolHeading("Workspaces",delegate{Go(Quick);},newButton),
                Gap(Wrap("Switch projects to load a folder, preferred agent and instructions."),3,5,0,14));
            if(active!=null)
                list.Children.Add(Gap(ActionBtn("Leave active workspace",delegate{
                    ToolsData.ActiveWorkspace=null;Save();Go(Workspaces);
                },Shade,Faint,"close"),0,0,0,9));
            foreach(var project in ToolsData.Workspaces)
            {
                var item=project;
                bool selected=item==active;
                var name=Row(Label(item.Title,15,Ink,true),selected?Gap(Symbol("tick",Mint,14),6):null);
                var helper=prefs.Team.Find(a=>a.Id==item.AgentId);
                var subtitle=Label(helper==null?item.Folder:helper.Name+"  ·  "+item.Folder,12,Faint);
                subtitle.ToolTip=item.Folder;
                var open=ButtonOf(Stack(name,Gap(subtitle,0,3)),delegate{ActivateWorkspace(item);},Clear,48,Double.NaN,"Switch to "+item.Title);
                open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                list.Children.Add(ToolCard(Pair(open,Row(
                    Square("folder","Open "+item.Title+" folder",delegate{OpenPath(item.Folder);},Mint),
                    Square("edit","Edit "+item.Title,delegate{workspaceEdit=item;Go(WorkspaceEdit);})))));
            }
            if(ToolsData.Workspaces.Count==0)list.Children.Add(ToolCard(Wrap("Create your first workspace to keep a project’s settings together.",14)));
            return Scroll(list);
        }

        void ActivateWorkspace(Workspace item)
        {
            if(!Directory.Exists(item.Folder)){Notify("This workspace folder has moved. Edit the workspace to choose its new location.");return;}
            ToolsData.ActiveWorkspace=item.Id;
            var agent=prefs.Team.Find(a=>a.Id==item.AgentId);
            if(agent!=null)prefs.Selected=prefs.Team.IndexOf(agent);
            Save();Go(Chat);Notify("Workspace active · "+item.Title);
        }

        FrameworkElement WorkspaceEditor()
        {
            var project=workspaceEdit;
            var title=Input(project==null?"":project.Title,36);
            var instructions=Input(project==null?"":project.Instructions,400,true);
            var folder=project==null?ToolsData.Active==null?prefs.Project:ToolsData.Active.Folder:project.Folder;
            var folderRow=new ContentControl {HorizontalContentAlignment=HorizontalAlignment.Stretch};
            Action pickButton=null;
            pickButton=delegate {folderRow.Content=SelectFolder(folder,delegate(string value){folder=value;pickButton();});};
            pickButton();
            var preferred=new ComboBox {Height=35,Padding=new Thickness(6,4,6,4),ItemsSource=prefs.Team,DisplayMemberPath="Name"};
            preferred.SelectedItem=project==null?Current:prefs.Team.Find(a=>a.Id==project.AgentId)??Current;
            AutomationProperties.SetName(preferred,"Preferred agent");
            var save=ActionBtn("Save workspace",delegate {
                string name=title.Text.Trim();
                if(name.Length==0 || !Directory.Exists(folder)){Notify("Enter a name and choose an existing folder.");return;}
                if(ToolsData.Workspaces.Exists(p=>p!=project && p.Title.Equals(name,StringComparison.CurrentCultureIgnoreCase)))
                    {Notify("A workspace with that name already exists.");return;}
                var item=project??new Workspace();
                item.Title=name;
                item.Folder=folder;
                item.Instructions=instructions.Text.Trim();
                item.AgentId=((Agent)preferred.SelectedItem).Id;
                if(project==null)ToolsData.Workspaces.Add(item);
                Save();Go(Workspaces);
            },Mint,Dark,"tick",40);
            var delete=project==null?null:ActionBtn("Delete",delegate {
                Confirm("Delete workspace?","Remove the saved workspace, its instructions and its chat history?",delegate{
                    if(ToolsData.ActiveWorkspace==project.Id)ToolsData.ActiveWorkspace=null;
                    foreach(var agent in prefs.Team)
                    {
                        agent.Log.RemoveAll(t=>t.InWorkspace(project.Id));
                        agent.SetDraft(project.Id,"");
                    }
                    ToolsData.Workspaces.Remove(project);Save();Go(Workspaces);
                });
            },Clear,Pink,"bin",40);
            return Scroll(Stack(ToolHeading(project==null?"New workspace":"Edit workspace",delegate{Go(Workspaces);}),
                Field("Name",title,39),Gap(Label("Project folder",13,Muted,true),0,12,0,6),folderRow,
                Gap(Label("Preferred agent",13,Muted,true),0,12,0,6),preferred,
                Field("Workspace instructions",instructions,93),
                Gap(Pair(delete??(FrameworkElement)new Border(),save),0,14)));
        }

        string handoffDraft;
        int handoffBack=Quick;
        void BeginHandoff(string draft)
        {
            handoffBack=page;
            handoffDraft=draft??HandoffDraft();
            Go(Handoff);
        }

        string TerminalFolder()
        {
            if(ToolsData.Active!=null)return ToolsData.Active.Folder;
            return String.IsNullOrEmpty(prefs.Project)?Path.Combine(home,"Workspace"):prefs.Project;
        }

        FrameworkElement HandoffPage()
        {
            var task=Input(handoffDraft,2200,true);
            var workspace=ToolsData.Active;
            string instructions=workspace==null?"":workspace.Instructions;
            bool include=!String.IsNullOrWhiteSpace(instructions);
            var preview=Wrap("",13,Ink);
            Action refresh=delegate{preview.Text=HandoffText(task.Text,include?instructions:"");};
            task.TextChanged+=delegate{refresh();};
            refresh();
            var includeButton=ActionBtn("Workspace instructions included",null,MintWell,Mint,"tick",32);
            includeButton.Click+=delegate{
                include=!include;
                includeButton.Content=Label(include?"Workspace instructions included":"Workspace instructions excluded",13,include?Mint:Muted,true);
                refresh();
            };
            Action<bool> sendTo=codex=>{
                if(String.IsNullOrWhiteSpace(task.Text)){Notify("Enter a task to hand off.");return;}
                Launch(codex,preview.Text);
            };
            var scrollContent=Stack(ToolHeading("Hand off a task",delegate{Go(handoffBack);}),
                Gap(Wrap("Review the exact text below. Opening one of these agents sends it to that tool, which may use the internet."),3,7),
                Gap(Wrap(TerminalFolder(),12,Mint),3,9),Field("Task",task,108),
                String.IsNullOrWhiteSpace(instructions)?null:Gap(includeButton,0,10),
                Gap(Label("Preview",13,Muted,true),0,11,0,5),Gap(Box(preview,Shade,10,9,Edge),0,0,0,7));
            var footer=Pair(ActionBtn("Open in Codex",delegate{sendTo(true);},MintWell,Mint,"terminal",40),
                ActionBtn("Open in Claude",delegate{sendTo(false);},Shade,Ink,"claude",40));
            var view=Layout(true,-1,0);
            Add(view,Scroll(scrollContent));
            Add(view,Gap(footer,0,10),1);
            return view;
        }

        static string HandoffText(string task,string instructions)
        {
            return String.IsNullOrWhiteSpace(instructions)?"Task\n"+task.Trim():
                "Workspace instructions\n"+instructions.Trim()+"\n\nTask\n"+task.Trim();
        }

        // Windows native argument quoting preserves quotes, backslashes and line breaks
        // in one argument without invoking a command shell.
        internal static string QuoteNativeArgument(string value)
        {
            var result=new StringBuilder("\"");
            int slashes=0;
            foreach(char c in value)
            {
                if(c=='\\'){slashes++;continue;}
                if(c=='"')result.Append('\\',slashes*2+1);
                else result.Append('\\',slashes);
                result.Append(c);
                slashes=0;
            }
            return result.Append('\\',slashes*2).Append('"').ToString();
        }
    }
}
