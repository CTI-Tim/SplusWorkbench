using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace SPlusWorkbench;

// Applies bracket and local symbol colors without modifying the source text or its undo stack.
/// <summary>
/// Colors bracket pairs and local symbols and optionally completes typed brackets.
/// </summary>
internal sealed class BracketEditing : DocumentColorizingTransformer
{
    private readonly TextEditor editor;
    private readonly Func<bool> autoCompleteEnabled;
    private readonly Func<CurlyBraceStyle> braceStyle;
    private readonly bool useColors;
    private readonly List<GeneratedCloser> generated = new List<GeneratedCloser>();
    private BracketSyntax? analysis;
    private SymbolSyntax? symbols;
    private ITextSourceVersion? analysisVersion;
    private Brush[] palette = Array.Empty<Brush>();
    private Brush unmatched = Brushes.Red;
    private Brush functionBrush = Brushes.Teal;
    private Brush eventBrush = Brushes.Purple;

    /// <summary>
    /// Connects the editor coloring and bracket completion handlers.
    /// </summary>
    public BracketEditing(TextEditor editor, AppearanceSettings appearance,
        Func<bool> autoCompleteEnabled, Func<CurlyBraceStyle> braceStyle, bool useColors)
    {
        this.editor = editor;
        this.autoCompleteEnabled = autoCompleteEnabled;
        this.braceStyle = braceStyle;
        this.useColors = useColors;

        UpdateAppearance(appearance);
        if (useColors)
            editor.TextArea.TextView.LineTransformers.Add(this);

        editor.TextChanged += DocumentTextChanged;
        editor.TextArea.TextEntering += TextEntering;
    }

    /// <summary>
    /// Rebuilds the bracket and symbol brushes for the selected editor background.
    /// </summary>
    public void UpdateAppearance(AppearanceSettings appearance)
    {
        bool dark = EditorPalette.IsDarkColor(appearance.GetPalette().Background);
        // Alternate cool and warm colors. Blue and green are never adjacent,
        // including when deep nesting wraps from the last color to the first.
        palette = dark
            ? new Brush[] { MakeBrush(103, 149, 255), MakeBrush(255, 211, 108),
                MakeBrush(72, 214, 143), MakeBrush(232, 151, 215) }
            : new Brush[] { MakeBrush(0, 65, 178), MakeBrush(135, 93, 0),
                MakeBrush(0, 114, 66), MakeBrush(156, 42, 126) };

        unmatched = dark ? MakeBrush(255, 114, 121) : MakeBrush(198, 30, 43);
        functionBrush = AppearanceTheme.Brush(appearance.GetPalette().Function);
        eventBrush = dark ? MakeBrush(255, 171, 218) : MakeBrush(155, 48, 122);
        if (useColors)
            editor.TextArea.TextView.Redraw();
    }

    private static Brush MakeBrush(byte red, byte green, byte blue)
    {
        SolidColorBrush brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    private BracketSyntax GetAnalysis()
    {
        // Cache the full-document nesting state once per edit, not once per
        // displayed line. This also keeps colors correct across line breaks.
        ITextSourceVersion version = editor.Document.Version;
        if (analysis == null || !ReferenceEquals(analysisVersion, version))
        {
            string text = editor.Document.Text;
            analysis = BracketSyntax.Analyze(text);
            symbols = useColors ? SymbolSyntax.Analyze(text, analysis) : null;
            analysisVersion = version;
        }
        return analysis;
    }

    private void DocumentTextChanged(object? sender, EventArgs e)
    {
        analysis = null;
        symbols = null;
        analysisVersion = null;
        RemoveInvalidClosers();

        // A changed bracket can affect the color of every following line.
        if (useColors)
            editor.TextArea.TextView.Redraw();
    }

    protected override void ColorizeLine(DocumentLine line)
    {
        BracketSyntax brackets = GetAnalysis();
        for (int offset = line.Offset; offset < line.EndOffset; offset++)
        {
            if (symbols != null && symbols.TryGetSymbol(offset, out (int Length, SymbolKind Kind) symbol))
            {
                Brush brush = symbol.Kind == SymbolKind.EventHandler ? eventBrush : functionBrush;
                // AvalonEdit provides the visual element in a callback. We
                // change its brush only, not the document text.
                ChangeLinePart(offset, offset + symbol.Length,
                    element => element.TextRunProperties.SetForegroundBrush(brush));
                offset += symbol.Length - 1;
            }
            else if (brackets.TryGetColor(offset, out int color))
            {
                Brush brush = color == BracketSyntax.UnmatchedClose ? unmatched : palette[color];
                ChangeLinePart(offset, offset + 1,
                    element => element.TextRunProperties.SetForegroundBrush(brush));
            }
        }
    }

    private void RemoveInvalidClosers()
    {
        for (int i = generated.Count - 1; i >= 0; i--)
        {
            GeneratedCloser closer = generated[i];
            if (closer.Anchor.IsDeleted || closer.Anchor.Offset >= editor.Document.TextLength ||
                editor.Document.GetCharAt(closer.Anchor.Offset) != closer.Character)
                generated.RemoveAt(i);
        }
    }

    private void TextEntering(object sender, TextCompositionEventArgs e)
    {
        if (editor.IsReadOnly || e.Text.Length != 1 ||
            editor.TextArea.Selection is RectangleSelection)
            return;

        char typed = e.Text[0];
        char close = BracketSyntax.ClosingFor(typed);
        if (close == '\0' && !BracketSyntax.IsClosing(typed))
            return;

        int start = editor.SelectionStart;
        int length = editor.SelectionLength;
        BracketSyntax syntax = GetAnalysis();
        if (!syntax.IsCodeAt(start))
            return;

        bool complete = autoCompleteEnabled();
        CurlyBraceStyle style = braceStyle();
        // Brace placement is independent of pair completion. Do not reformat
        // selected code or paste operations; the original pair behavior remains.
        if (typed == '{' && length == 0 && style != CurlyBraceStyle.Disabled)
        {
            BraceFormatting.Edit? edit = BraceFormatting.Plan(editor.Document.Text, start,
                style, complete, editor.Options.IndentationSize, syntax);
            if (edit != null)
            {
                using (editor.Document.RunUpdate())
                {
                    editor.Document.Replace(edit.Offset, edit.Length, edit.Text);
                    if (edit.ClosingOffset.HasValue)
                        TrackCloser(edit.Offset + edit.ClosingOffset.Value, '}');
                    editor.Select(edit.Offset + edit.CaretOffset, 0);
                }
                editor.TextArea.Caret.BringCaretToView();
                e.Handled = true;
                return;
            }
        }

        if (!complete)
            return;

        if (close == '\0')
        {
            // Only skip closing brackets that Workbench inserted, not just any
            // existing closing character in the file.
            if (length != 0)
                return;
            RemoveInvalidClosers();
            for (int i = 0; i < generated.Count; i++)
            {
                GeneratedCloser closer = generated[i];
                if (closer.Character != typed)
                    continue;

                int closingOffset = closer.Anchor.Offset;
                if (closingOffset != start &&
                    (typed != '}' || style == CurlyBraceStyle.Disabled ||
                     !CanSkipFormattedCloser(start, closingOffset)))
                    continue;

                generated.RemoveAt(i);
                editor.Select(closingOffset + 1, 0);
                editor.TextArea.Caret.BringCaretToView();
                e.Handled = true;
                return;
            }
            return;
        }

        string selected = editor.SelectedText;
        // The editor has no read-only subsections other than whole-document
        // read-only mode, checked above. The replacement is one undo operation.
        using (editor.Document.RunUpdate())
        {
            editor.Document.Replace(start, length, typed + selected + close);
            TrackCloser(start + length + 1, close);
            editor.Select(start + 1, length);
        }

        editor.TextArea.Caret.BringCaretToView();
        e.Handled = true;
    }

    private void TrackCloser(int offset, char close)
    {
        TextAnchor anchor = editor.Document.CreateAnchor(offset);
        anchor.MovementType = AnchorMovementType.AfterInsertion;
        generated.Add(new GeneratedCloser(anchor, close));
    }

    private bool CanSkipFormattedCloser(int start, int closingOffset)
    {
        // A programmer typing a closing brace on an empty body line may
        // step over the generated brace on the following line instead.
        // Never skip across any source code or another closing bracket.
        if (closingOffset <= start)
            return false;

        DocumentLine line = editor.Document.GetLineByOffset(start);
        string whitespace = editor.Document.GetText(line.Offset, closingOffset - line.Offset);
        return string.IsNullOrWhiteSpace(whitespace);
    }

    private sealed class GeneratedCloser
    {
        public TextAnchor Anchor { get; }
        public char Character { get; }

        public GeneratedCloser(TextAnchor anchor, char character)
        {
            Anchor = anchor;
            Character = character;
        }
    }
}
