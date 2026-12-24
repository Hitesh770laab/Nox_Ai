using System;
using System.Collections.Generic;
using System.Linq;

namespace Nox
{
    internal sealed class Organizer
    {
        public List<Workspace> Workspaces { get; set; }
        public List<NoteEntry> Notes { get; set; }
        public List<LocalReminder> Reminders { get; set; }
        public List<GameEntry> Games { get; set; }
        public string ActiveWorkspace { get; set; }
        public bool SpeechEnabled { get; set; }
        public bool Quiet { get; set; }
        public bool GameSummary { get; set; }
        public int GridBest { get; set; }
        public int RallyBest { get; set; }

        public Organizer()
        {
            Workspaces=new List<Workspace>();
            Notes=new List<NoteEntry>();
            Reminders=new List<LocalReminder>();
            Games=new List<GameEntry>();
            GameSummary=true;
        }

        public Workspace Active
        {
            get { return Workspaces.Find(p=>p.Id==ActiveWorkspace); }
        }
    }

    internal sealed class Workspace
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Folder { get; set; }
        public string AgentId { get; set; }
        public string Instructions { get; set; }
        public Workspace() { Id=Guid.NewGuid().ToString("N"); }
    }

    internal sealed class NoteEntry
    {
        public string Title { get; set; }
        public string Text { get; set; }
        public bool Pinned { get; set; }
        public bool Checklist { get; set; }
        public List<int> Checked { get; set; }
        public NoteEntry() { Checked=new List<int>(); }
    }

    internal sealed class LocalReminder
    {
        public string Text { get; set; }
        public long DueUtcTicks { get; set; }
        public bool Delivered { get; set; }
        public DateTime LocalTime() { return new DateTime(DueUtcTicks,DateTimeKind.Utc).ToLocalTime(); }
    }

    internal sealed class GameEntry
    {
        public string Title { get; set; }
        public string Launch { get; set; }
        public string ProcessPath { get; set; }
        public long LastEndedUtcTicks { get; set; }
        public int Sessions { get; set; }
        public long PlaySeconds { get; set; }
        public long LastSeconds { get; set; }
    }
}
