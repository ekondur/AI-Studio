using Microsoft.Extensions.AI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AI_Studio.Helpers
{
    // Only text and roles survive a switch. Never retain editor snapshots or apply actions.
    internal sealed class SavedChat
    {
        public ChatMessage[] Messages { get; }
        public ChatMessage[] Context { get; }
        public string Draft { get; }
        public string Title { get; }

        internal SavedChat(IEnumerable<ChatMessage> messages, IEnumerable<ChatMessage> context, string draft)
        {
            Messages = Copy(messages);
            Context = Copy(context);
            Draft = draft;
            var text = Messages.FirstOrDefault()?.Text ?? draft;
            var summary = text.Substring(0, Math.Min(text.Length, 72)).Replace('\r', ' ').Replace('\n', ' ').Trim();
            Title = $"{DateTime.Now:t}   {summary}";
        }

        private static ChatMessage[] Copy(IEnumerable<ChatMessage> messages) =>
            messages.Select(m => new ChatMessage(m.Role, m.Text)).ToArray();

        public override string ToString() => Title;
    }

    internal sealed class ChatHistory
    {
        private readonly List<SavedChat> _entries = new List<SavedChat>();
        internal IReadOnlyList<SavedChat> Entries => _entries;

        internal void Archive(List<ChatMessage> messages, List<ChatMessage> context, string draft, bool commandStreaming)
        {
            if (commandStreaming)
            {
                return;
            }
            var count = messages.Count;
            if (count > 0 && messages[count - 1].Role == ChatRole.User)
            {
                // Keep an interrupted prompt editable without replaying it twice.
                draft = messages[--count].Text;
            }
            if (count == 0 && string.IsNullOrWhiteSpace(draft))
            {
                return;
            }

            _entries.Insert(0, new SavedChat(messages.Take(count), context, draft));
            if (_entries.Count > 20)
            {
                _entries.RemoveAt(_entries.Count - 1);
            }
        }

        internal void Remove(SavedChat chat) => _entries.Remove(chat);
        internal void Clear() => _entries.Clear();
    }
}
