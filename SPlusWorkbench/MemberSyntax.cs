using System;
using System.Collections.Generic;

namespace SPlusWorkbench;

/// <summary>
/// Finds members of SIMPL+ sockets and structures from declarations in one
/// source document. This is a lightweight declaration scanner, not a compiler.
/// </summary>
internal static class MemberSyntax
{
    internal sealed record Member(string Name, string Type);
    private sealed record Token(string Text, int Offset)
    {
        public int End => Offset + Text.Length;
    }

    private static readonly HashSet<string> ScalarTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "INTEGER", "SIGNED_INTEGER", "LONG_INTEGER", "SIGNED_LONG_INTEGER", "STRING",
        "BUFFER", "DIGITAL_INPUT", "DIGITAL_OUTPUT", "ANALOG_INPUT", "ANALOG_OUTPUT",
        "STRING_INPUT", "STRING_OUTPUT", "BUFFER_INPUT", "INTEGER_PARAMETER",
        "SIGNED_INTEGER_PARAMETER", "LONG_INTEGER_PARAMETER", "SIGNED_LONG_INTEGER_PARAMETER",
        "STRING_PARAMETER"
    };

    /// <summary>
    /// Resolves the expression directly to the left of a typed period.
    /// Array subscripts and nested structure members are supported.
    /// </summary>
    public static List<Member> FindMembers(string source, int dot)
    {
        List<Member> empty = new List<Member>();
        if (dot < 1 || dot >= source.Length || source[dot] != '.')
            return empty;

        BracketSyntax lexical = BracketSyntax.Analyze(source);
        if (!lexical.IsCodeAt(dot))
            return empty;

        List<Token> tokens = Tokenize(source, lexical);
        int period = tokens.FindIndex(token => token.Offset == dot);
        if (period <= 0 || !OnlySpaces(source, tokens[period - 1].End, dot))
            return empty;

        List<string> expression = new List<string>();
        int position = period - 1;
        while (true)
        {
            // Walk backwards over an array subscript, including nested
            // subscripts in the index expression.
            while (position >= 0 && tokens[position].Text == "]")
            {
                position = FindOpening(tokens, position, "[", "]") - 1;
            }
            if (position < 0 || !IsIdentifier(tokens[position].Text))
                return empty;

            expression.Add(tokens[position].Text);
            if (position == 0 || tokens[position - 1].Text != ".")
                break;

            position -= 2;
        }
        expression.Reverse();

        Dictionary<string, List<Member>> types = new Dictionary<string, List<Member>>(StringComparer.OrdinalIgnoreCase);
        AddSocketTypes(types);
        Dictionary<int, int> structures = CollectStructures(tokens, types);
        CollectFields(tokens, structures, types);

        // Keep only the scopes that contain the current expression. This
        // prevents a local from another function from becoming a suggestion.
        List<Dictionary<string, string>> scopes = new List<Dictionary<string, string>>
        {
            NewScope()
        };
        for (int i = 0; i < period;)
        {
            if (structures.TryGetValue(i, out int structureEnd))
            {
                i = structureEnd + 1;
                continue;
            }

            string token = tokens[i].Text;
            if (token == "{")
                scopes.Add(NewScope());
            else if (token == "}" && scopes.Count > 1)
                scopes.RemoveAt(scopes.Count - 1);
            else if (IsDeclarationStart(tokens, i) && IsKnownType(types, token) &&
                TryReadDeclaration(tokens, i, period, out List<Member> variables, out int end))
            {
                foreach (Member variable in variables)
                    scopes[scopes.Count - 1][variable.Name] = variable.Type;
                i = end + 1;
                continue;
            }
            i++;
        }

        string? type = null;
        for (int i = scopes.Count - 1; i >= 0; i--)
            if (scopes[i].TryGetValue(expression[0], out type))
                break;
        if (type == null)
            return empty;

        // Resolve each intermediate field through its own declared type.
        for (int i = 1; i < expression.Count; i++)
        {
            if (!types.TryGetValue(type, out List<Member>? fields))
                return empty;
            Member? member = fields.Find(field => field.Name.Equals(expression[i], StringComparison.OrdinalIgnoreCase));
            if (member == null)
                return empty;
            type = member.Type;
        }

        return types.TryGetValue(type, out List<Member>? members)
            ? new List<Member>(members) : empty;
    }

    private static Dictionary<string, string> NewScope()
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    private static void AddSocketTypes(Dictionary<string, List<Member>> types)
    {
        // All three native socket declarations expose the same two fields.
        List<Member> socketFields = new List<Member>
        {
            new Member("SocketStatus", "INTEGER"),
            new Member("SocketRxBuf", "STRING")
        };
        types.Add("TCP_CLIENT", socketFields);
        types.Add("TCP_SERVER", socketFields);
        types.Add("UDP_SOCKET", socketFields);
    }

    private static bool IsKnownType(Dictionary<string, List<Member>> types, string name)
    {
        return types.ContainsKey(name) || ScalarTypes.Contains(name);
    }

    private static Dictionary<int, int> CollectStructures(List<Token> tokens,
        Dictionary<string, List<Member>> types)
    {
        Dictionary<int, int> structures = new Dictionary<int, int>();
        for (int i = 0; i + 2 < tokens.Count; i++)
        {
            if (!tokens[i].Text.Equals("STRUCTURE", StringComparison.OrdinalIgnoreCase) ||
                !IsIdentifier(tokens[i + 1].Text) || tokens[i + 2].Text != "{")
                continue;

            int end = FindClosing(tokens, i + 2, "{", "}");
            if (end < 0)
                continue;

            // Keep built-in types authoritative. Invalid duplicate names
            // are left to the compiler instead of replacing socket fields.
            structures.Add(i, end);
            if (!types.ContainsKey(tokens[i + 1].Text) && !ScalarTypes.Contains(tokens[i + 1].Text))
                types.Add(tokens[i + 1].Text, new List<Member>());
            i = end;
        }
        return structures;
    }

    private static void CollectFields(List<Token> tokens, Dictionary<int, int> structures,
        Dictionary<string, List<Member>> types)
    {
        HashSet<string> collected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "TCP_CLIENT", "TCP_SERVER", "UDP_SOCKET"
        };
        foreach (KeyValuePair<int, int> structure in structures)
        {
            string name = tokens[structure.Key + 1].Text;
            if (!types.TryGetValue(name, out List<Member>? fields) || !collected.Add(name))
                continue;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = structure.Key + 3; i < structure.Value; i++)
            {
                if (!IsDeclarationStart(tokens, i) || !IsKnownType(types, tokens[i].Text) ||
                    !TryReadDeclaration(tokens, i, structure.Value, out List<Member> declaration, out int last))
                    continue;

                foreach (Member field in declaration)
                    if (seen.Add(field.Name))
                        fields.Add(field);
                i = last;
            }
        }
    }

    private static bool IsDeclarationStart(List<Token> tokens, int index)
    {
        if (index == 0)
            return true;

        string previous = tokens[index - 1].Text;
        return previous == ";" || previous == "{" || previous == "}" ||
            previous.Equals("VOLATILE", StringComparison.OrdinalIgnoreCase) ||
            previous.Equals("NONVOLATILE", StringComparison.OrdinalIgnoreCase) ||
            previous.Equals("DYNAMIC", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryReadDeclaration(List<Token> tokens, int start, int limit,
        out List<Member> members, out int end)
    {
        members = new List<Member>();
        end = start;
        string type = tokens[start].Text;
        int i = start + 1;
        while (i < limit)
        {
            if (!IsIdentifier(tokens[i].Text))
                return false;
            members.Add(new Member(tokens[i++].Text, type));

            // String sizes and array dimensions are part of the declaration
            // but not part of the identifier inserted by completion.
            while (i < limit && tokens[i].Text == "[")
            {
                int close = FindClosing(tokens, i, "[", "]");
                if (close < 0 || close >= limit)
                    return false;
                i = close + 1;
            }
            if (i >= limit)
                return false;
            if (tokens[i].Text == ";")
            {
                end = i;
                return true;
            }
            if (tokens[i].Text != ",")
                return false;
            i++;
        }
        return false;
    }

    private static int FindClosing(List<Token> tokens, int start, string open, string close)
    {
        int depth = 0;
        for (int i = start; i < tokens.Count; i++)
        {
            if (tokens[i].Text == open)
                depth++;
            else if (tokens[i].Text == close && --depth == 0)
                return i;
        }
        return -1;
    }

    private static int FindOpening(List<Token> tokens, int end, string open, string close)
    {
        int depth = 0;
        for (int i = end; i >= 0; i--)
        {
            if (tokens[i].Text == close)
                depth++;
            else if (tokens[i].Text == open && --depth == 0)
                return i;
        }
        return -1;
    }

    private static bool OnlySpaces(string text, int start, int end)
    {
        for (int i = start; i < end; i++)
            if (text[i] != ' ' && text[i] != '\t')
                return false;
        return true;
    }

    private static bool IsIdentifierStart(char value)
    {
        return char.IsLetter(value) || value == '_';
    }

    internal static bool IsIdentifierPart(char value)
    {
        return char.IsLetterOrDigit(value) || value == '_' || value == '$';
    }

    private static bool IsIdentifier(string value)
    {
        return value.Length > 0 && IsIdentifierStart(value[0]);
    }

    private static List<Token> Tokenize(string text, BracketSyntax lexical)
    {
        List<Token> tokens = new List<Token>();
        for (int i = 0; i < text.Length;)
        {
            if (!lexical.IsCodeAt(i) || char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }

            char value = text[i];
            if (value == '#')
            {
                // Directives are not declarations. The lexical scan already
                // masks the contents of module help blocks.
                while (i < text.Length && text[i] != '\r' && text[i] != '\n')
                    i++;
                continue;
            }
            if (value == '"' || (value == '/' && i + 1 < text.Length &&
                (text[i + 1] == '/' || text[i + 1] == '*')))
            {
                i++;
                continue;
            }

            int start = i++;
            if (IsIdentifierStart(value) || char.IsDigit(value))
                while (i < text.Length && lexical.IsCodeAt(i) && IsIdentifierPart(text[i]))
                    i++;

            tokens.Add(new Token(text.Substring(start, i - start), start));
        }
        return tokens;
    }
}
