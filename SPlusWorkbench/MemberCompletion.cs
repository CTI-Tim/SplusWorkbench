using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;

namespace SPlusWorkbench;

/// <summary>
/// Connects a source editor to AvalonEdit's nonmodal member-completion popup.
/// </summary>
internal sealed class MemberCompletion
{
    private readonly TextEditor editor;
    private readonly Func<bool> enabled;
    private readonly Action<string> report;
    private CompletionWindow? window;

    public bool IsOpen => window != null;

    public MemberCompletion(TextEditor editor, Func<bool> enabled, Action<string> report)
    {
        this.editor = editor;
        this.enabled = enabled;
        this.report = report;
        editor.TextArea.TextEntered += TextEntered;
        editor.TextArea.TextEntering += TextEntering;
        editor.Unloaded += EditorUnloaded;
    }

    public void Close()
    {
        window?.Close();
    }

    private void EditorUnloaded(object sender, System.Windows.RoutedEventArgs e)
    {
        Close();
    }

    private void TextEntering(object sender, TextCompositionEventArgs e)
    {
        // Do not automatically insert the selected member when punctuation
        // is typed. The programmer chooses the member with Enter or Tab.
        if (window != null && (e.Text.Length != 1 || !MemberSyntax.IsIdentifierPart(e.Text[0])))
            Close();
    }

    private void TextEntered(object sender, TextCompositionEventArgs e)
    {
        if (!enabled() || editor.IsReadOnly || e.Text != ".")
            return;

        Close();
        try
        {
            List<MemberSyntax.Member> members = MemberSyntax.FindMembers(editor.Text, editor.CaretOffset - 1);
            if (members.Count == 0)
                return;

            CompletionWindow popup = new CompletionWindow(editor.TextArea)
            {
                Width = 260,
                MaxHeight = 260,
                Background = editor.Background,
                Foreground = editor.Foreground
            };
            window = popup;
            popup.Closed += PopupClosed;
            popup.CompletionList.Background = editor.Background;
            popup.CompletionList.Foreground = editor.Foreground;
            popup.CompletionList.IsFiltering = true;
            foreach (MemberSyntax.Member member in members)
                popup.CompletionList.CompletionData.Add(new MemberItem(member));

            popup.Show();
            if (popup.CompletionList.ListBox != null)
            {
                popup.CompletionList.ListBox.Background = editor.Background;
                popup.CompletionList.ListBox.Foreground = editor.Foreground;
            }
            popup.CompletionList.SelectItem("");
        }
        catch (Exception ex)
        {
            Close();
            report("Member completion unavailable: " + ex.Message);
        }
    }

    private void PopupClosed(object? sender, EventArgs e)
    {
        if (ReferenceEquals(window, sender))
            window = null;
    }

    private sealed class MemberItem : ICompletionData
    {
        private readonly MemberSyntax.Member member;

        public MemberItem(MemberSyntax.Member member)
        {
            this.member = member;
        }

        public ImageSource? Image => null;
        public string Text => member.Name;
        public object Content => member.Name + "  (" + member.Type + ")";
        public object? Description => null;
        public double Priority => 0;

        public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
        {
            if (textArea.Document == null || textArea.ReadOnlySectionProvider.CanInsert(completionSegment.Offset) == false)
                return;

            int offset = completionSegment.Offset;
            textArea.Document.Replace(offset, completionSegment.Length, Text);
            textArea.Caret.Offset = offset + Text.Length;
        }
    }
}
