using System;

namespace SPlusWorkbench;

/// <summary>
/// Controls placement of new curly braces independently of bracket completion.
/// </summary>
public enum CurlyBraceStyle
{
    Disabled,
    KAndR,
    Allman
}

/// <summary>
/// Plans a local edit when the programmer types an opening curly brace.
/// No document or UI state is changed here.
/// </summary>
internal static class BraceFormatting
{
    internal sealed record Edit(int Offset, int Length, string Text, int CaretOffset, int? ClosingOffset);

    /// <summary>
    /// Formats a brace at the end of a code line or on its own line.
    /// Returns null when the edit would move existing code or a comment.
    /// </summary>
    public static Edit? Plan(string text, int caret, CurlyBraceStyle style,
        bool complete, int tabSize, BracketSyntax syntax)
    {
        if (style == CurlyBraceStyle.Disabled || caret < 0 || caret > text.Length ||
            !syntax.IsCodeAt(caret))
            return null;

        int lineStart = FindLineStart(text, caret);
        int lineEnd = caret;
        while (lineEnd < text.Length && text[lineEnd] != '\r' && text[lineEnd] != '\n')
        {
            if (!IsIndent(text[lineEnd]))
                return null; // Leave existing source to the right untouched.
            lineEnd++;
        }

        int contentStart = SkipIndent(text, lineStart, caret);
        int contentEnd = TrimIndent(text, contentStart, caret);
        string indent = text.Substring(lineStart, contentStart - lineStart);
        string newline = GetNewline(text, lineEnd, lineStart);
        int start;
        string prefix;

        if (contentStart < contentEnd)
        {
            if (!CanAttach(text, contentStart, contentEnd, syntax))
                return null;

            start = contentEnd;
            prefix = style == CurlyBraceStyle.KAndR ? " " : newline + indent;
        }
        else
        {
            // The user may have pressed Enter before typing the brace.
            // Only join the immediately preceding code line, never cross a
            // blank line or move an end-of-line comment.
            int previousEnd = lineStart;
            if (previousEnd > 0 && text[previousEnd - 1] == '\n')
                previousEnd--;
            if (previousEnd > 0 && text[previousEnd - 1] == '\r')
                previousEnd--;

            int previousStart = FindLineStart(text, previousEnd);
            int previousContent = SkipIndent(text, previousStart, previousEnd);
            int previousTrimmed = TrimIndent(text, previousContent, previousEnd);

            if (lineStart > 0 && CanAttach(text, previousContent, previousTrimmed, syntax))
            {
                indent = text.Substring(previousStart, previousContent - previousStart);
                start = previousTrimmed;
                prefix = style == CurlyBraceStyle.KAndR ? " " : newline + indent;
            }
            else
            {
                start = lineStart;
                prefix = indent;
            }
        }

        string replacement = prefix + "{";
        int caretOffset = replacement.Length;
        int? closingOffset = null;
        if (complete)
        {
            // Keep the body's indentation consistent with the editor's tab size.
            replacement += newline + indent + new string(' ', Math.Clamp(tabSize, 1, 8));
            caretOffset = replacement.Length;
            replacement += newline + indent;
            closingOffset = replacement.Length;
            replacement += "}";
        }

        return new Edit(start, lineEnd - start, replacement, caretOffset, closingOffset);
    }

    private static bool CanAttach(string text, int start, int end, BracketSyntax syntax)
    {
        if (start >= end || text[start] == '#' || !syntax.IsCodeAt(start) ||
            !syntax.IsCodeAt(end - 1))
            return false;

        // These endings cover event handlers, functions, control statements
        // and structure names. Do not join to completed statements or braces.
        char last = text[end - 1];
        return last == ')' || last == ']' || last == '_' || last == '$' ||
            char.IsLetterOrDigit(last);
    }

    private static bool IsIndent(char value)
    {
        return value == ' ' || value == '\t';
    }

    private static int FindLineStart(string text, int offset)
    {
        while (offset > 0 && text[offset - 1] != '\r' && text[offset - 1] != '\n')
            offset--;
        return offset;
    }

    private static int SkipIndent(string text, int start, int end)
    {
        while (start < end && IsIndent(text[start]))
            start++;
        return start;
    }

    private static int TrimIndent(string text, int start, int end)
    {
        while (end > start && IsIndent(text[end - 1]))
            end--;
        return end;
    }

    private static string GetNewline(string text, int lineEnd, int lineStart)
    {
        // Prefer the nearby newline so editing a legacy file does not mix
        // newline conventions in newly inserted blocks.
        if (lineEnd < text.Length)
        {
            if (text[lineEnd] == '\r' && lineEnd + 1 < text.Length && text[lineEnd + 1] == '\n')
                return "\r\n";
            return text[lineEnd].ToString();
        }
        if (lineStart > 0)
        {
            if (text[lineStart - 1] == '\n' && lineStart > 1 && text[lineStart - 2] == '\r')
                return "\r\n";
            return text[lineStart - 1].ToString();
        }
        return Environment.NewLine;
    }
}
