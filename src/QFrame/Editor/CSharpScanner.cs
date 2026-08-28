using System;
using System.Collections.Generic;
using System.Text;

namespace QFrame.Editor
{
    public enum TokenKind
    {
        Whitespace,
        Identifier,
        Keyword,
        Comment,
        String,
        Number,
        Operator,
        Preprocessor,
        Unknown
    }

    public sealed class LineToken
    {
        public int Start;
        public int Length;
        public TokenKind Kind;
        public string Text;
    }

    public sealed class ScanState
    {
        public bool InBlockComment;
        public bool InVerbatimString;
    }

    public static class CSharpScanner
    {
        private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
            "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
            "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
            "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
            "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
            "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
            "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw",
            "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using",
            "virtual", "void", "volatile", "while", "var", "get", "set", "add", "remove", "value",
            "partial", "yield", "where", "when", "nameof", "dynamic", "async", "await", "global",
            "null", "params"
        };

        public static bool IsKeyword(string word)
        {
            return Keywords.Contains(word);
        }

        public static bool IsIdentifierChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        public static bool IsWordChar(char c)
        {
            return IsIdentifierChar(c);
        }

        public static List<LineToken> TokenizeLine(string line, ScanState state)
        {
            List<LineToken> tokens = new List<LineToken>();
            if (line == null) line = "";
            int i = 0;
            int len = line.Length;
            while (i < len)
            {
                char c = line[i];

                if (state.InBlockComment)
                {
                    int end = line.IndexOf("*/", i);
                    if (end < 0)
                    {
                        AddToken(tokens, line, i, len - i, TokenKind.Comment);
                        return tokens;
                    }
                    AddToken(tokens, line, i, end - i + 2, TokenKind.Comment);
                    state.InBlockComment = false;
                    i = end + 2;
                    continue;
                }

                if (state.InVerbatimString)
                {
                    int j = i;
                    while (j < len)
                    {
                        if (line[j] == '"')
                        {
                            if (j + 1 < len && line[j + 1] == '"') { j += 2; continue; }
                            break;
                        }
                        j++;
                    }
                    if (j >= len)
                    {
                        AddToken(tokens, line, i, len - i, TokenKind.String);
                        state.InVerbatimString = false;
                        return tokens;
                    }
                    AddToken(tokens, line, i, j - i + 1, TokenKind.String);
                    state.InVerbatimString = false;
                    i = j + 1;
                    continue;
                }

                if (c == ' ' || c == '\t')
                {
                    int j = i;
                    while (j < len && (line[j] == ' ' || line[j] == '\t')) j++;
                    AddToken(tokens, line, i, j - i, TokenKind.Whitespace);
                    i = j;
                    continue;
                }

                if (c == '#' && i == 0)
                {
                    AddToken(tokens, line, 0, len, TokenKind.Preprocessor);
                    return tokens;
                }

                if (c == '"')
                {
                    int j = i + 1;
                    while (j < len)
                    {
                        if (line[j] == '\\' && j + 1 < len) { j += 2; continue; }
                        if (line[j] == '"') break;
                        j++;
                    }
                    if (j >= len)
                    {
                        AddToken(tokens, line, i, len - i, TokenKind.String);
                        i = len;
                        continue;
                    }
                    AddToken(tokens, line, i, j - i + 1, TokenKind.String);
                    i = j + 1;
                    continue;
                }

                if (c == '\'')
                {
                    int j = i + 1;
                    while (j < len)
                    {
                        if (line[j] == '\\' && j + 1 < len) { j += 2; continue; }
                        if (line[j] == '\'') break;
                        j++;
                    }
                    if (j >= len)
                    {
                        AddToken(tokens, line, i, len - i, TokenKind.String);
                        i = len;
                        continue;
                    }
                    AddToken(tokens, line, i, j - i + 1, TokenKind.String);
                    i = j + 1;
                    continue;
                }

                if (c == '@' && i + 1 < len && line[i + 1] == '"')
                {
                    int j = i + 2;
                    while (j < len)
                    {
                        if (line[j] == '"')
                        {
                            if (j + 1 < len && line[j + 1] == '"') { j += 2; continue; }
                            break;
                        }
                        j++;
                    }
                    if (j >= len)
                    {
                        AddToken(tokens, line, i, len - i, TokenKind.String);
                        state.InVerbatimString = true;
                        i = len;
                        continue;
                    }
                    AddToken(tokens, line, i, j - i + 1, TokenKind.String);
                    i = j + 1;
                    continue;
                }

                if (c == '/' && i + 1 < len && line[i + 1] == '/')
                {
                    AddToken(tokens, line, i, len - i, TokenKind.Comment);
                    return tokens;
                }

                if (c == '/' && i + 1 < len && line[i + 1] == '*')
                {
                    int end = line.IndexOf("*/", i + 2);
                    if (end < 0)
                    {
                        AddToken(tokens, line, i, len - i, TokenKind.Comment);
                        state.InBlockComment = true;
                        return tokens;
                    }
                    AddToken(tokens, line, i, end - i + 2, TokenKind.Comment);
                    i = end + 2;
                    continue;
                }

                if (char.IsLetter(c) || c == '_')
                {
                    int j = i + 1;
                    while (j < len && IsIdentifierChar(line[j])) j++;
                    string word = line.Substring(i, j - i);
                    TokenKind kind = Keywords.Contains(word) ? TokenKind.Keyword : TokenKind.Identifier;
                    AddToken(tokens, line, i, j - i, kind);
                    i = j;
                    continue;
                }

                if (char.IsDigit(c))
                {
                    int j = i + 1;
                    while (j < len && (char.IsLetterOrDigit(line[j]) || line[j] == '_')) j++;
                    if (j < len && line[j] == '.' && j + 1 < len && char.IsDigit(line[j + 1]))
                    {
                        j++;
                        while (j < len && (char.IsLetterOrDigit(line[j]) || line[j] == '_')) j++;
                    }
                    AddToken(tokens, line, i, j - i, TokenKind.Number);
                    i = j;
                    continue;
                }

                int k = i + 1;
                if (k < len)
                {
                    string two = line.Substring(i, 2);
                    if (two == "==" || two == "!=" || two == "<=" || two == ">=" ||
                        two == "&&" || two == "||" || two == "+=" || two == "-=" ||
                        two == "*=" || two == "/=" || two == "%=" || two == "++" ||
                        two == "--" || two == "->" || two == "??" || two == "=>" ||
                        two == "<<" || two == ">>" || two == "|=" || two == "&=" ||
                        two == "^=")
                    {
                        AddToken(tokens, line, i, 2, TokenKind.Operator);
                        i = k + 1;
                        continue;
                    }
                }
                AddToken(tokens, line, i, 1, TokenKind.Operator);
                i = k;
            }
            return tokens;
        }

        private static void AddToken(List<LineToken> tokens, string line, int start, int length, TokenKind kind)
        {
            LineToken t = new LineToken();
            t.Start = start;
            t.Length = length;
            t.Kind = kind;
            t.Text = line.Substring(start, length);
            tokens.Add(t);
        }
    }
}
