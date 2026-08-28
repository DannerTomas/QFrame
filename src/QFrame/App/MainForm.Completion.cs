using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using QFrame.Compiler;
using QFrame.Debugger;
using QFrame.Editor;
using QFrame.IntelliSense;
using QFrame.Project;
using QFrame.UI;

namespace QFrame
{
    public sealed partial class MainForm : Form
    {
        // Monotonic id used to discard completion results that arrived after the
        // caret moved on or a newer request was issued.
        private int _completionReqId;

        private void ShowCompletion(bool force)
        {
            if (!force && !_settings.AutoComplete) return;
            if (_debugging) return;
            // If another application has the foreground, never show (or re-show)
            // the popup; otherwise the completion timer would pop it right back
            // up after the window lost focus.
            if (NativeMethods.GetForegroundWindow() != Handle)
            {
                if (_completionPopup.IsOpen) _completionPopup.HidePopup();
                return;
            }
            OpenDoc doc = ActiveDoc;
            if (doc == null) return;
            TextEditor editor = doc.Editor;
            // The user may have moved on to another pane (AI chat, search box…)
            // while the completion timer was pending; never pop the popup or
            // steal focus back to the editor in that case.
            if (!editor.HasInputFocus)
            {
                if (_completionPopup.IsOpen) _completionPopup.HidePopup();
                return;
            }
            if (!force && DateTime.Now < _completionSuppressUntil) return;
            if (!System.IO.Path.GetExtension(doc.FileName).Equals(".cs", StringComparison.OrdinalIgnoreCase)) return;
            if (editor.Core.LineCount == 0) return;
            // Never offer completions while the caret is inside a string or
            // character literal, or inside a comment.
            bool inLiteral, inComment;
            StringLiteralScan.Scan(editor.Core.Lines, editor.CaretLine, editor.CaretCol,
                out inLiteral, out inComment);
            if (inLiteral || inComment)
            {
                _completionPopup.HidePopup();
                return;
            }
            if (!force && !ShouldAutoComplete(editor))
            {
                _completionPopup.HidePopup();
                return;
            }
            // Capture the inputs on the UI thread, then run the (possibly slow)
            // Roslyn work on a background thread so the mouse/cursor never stalls
            // while the first compilation is built.
            string file = editor.FileName;
            string text = editor.Text;
            int line = editor.CaretLine;
            int col = editor.CaretCol;
            int reqId = ++_completionReqId;
            Task.Run(() =>
            {
                return GetRoslynCompletions(file, text, line, col);
            }).ContinueWith(t =>
            {
                try
                {
                    CompletionResult res = (t.Exception == null) ? t.Result : null;
                    // Runs on the UI thread (captured sync context): any further
                    // UI access is safe here.
                    if (reqId != _completionReqId) return;      // superseded
                    if (!editor.HasInputFocus) return;
                    if (editor.CaretLine != line || editor.CaretCol != col) return; // moved on
                    if (res == null || res.Items.Count == 0)
                    {
                        if (_projectIndexDirty) RebuildProjectIndex();
                        FileContext ctx = FileContextParser.Parse(editor.Core.Lines, line);
                        res = CompletionProvider.GetCompletions(editor.Core.Lines, line, col,
                            force, ctx, _projectTypeNames, _projectIndex);
                    }
                    ShowCompletionResult(force, editor, res, line, col);
                }
                catch { }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ShowCompletionResult(bool force, TextEditor editor, CompletionResult res, int line, int col)
        {
            if (res == null || res.Items.Count == 0)
            {
                _completionPopup.HidePopup();
                return;
            }
            string prefix = editor.Core.GetWordAt(line, col) ?? "";
            SortCompletionsByPrefix(res.Items, prefix);
            if (_completionPopup.IsOpen)
            {
                if (SameCompletionItems(_lastCompletionResult, res) &&
                    _lastCompletionLine == line && _lastCompletionCol == col)
                {
                    _completionPopup.Reposition(editor.GetCaretScreenPosition(), editor.GetCaretLineTopScreenY());
                    return;
                }
                _lastCompletionResult = res;
                _lastCompletionLine = line;
                _lastCompletionCol = col;
                _completionPopup.UpdateFilter(res.Items);
                _completionPopup.Reposition(editor.GetCaretScreenPosition(), editor.GetCaretLineTopScreenY());
                return;
            }
            _lastCompletionResult = res;
            _lastCompletionLine = line;
            _lastCompletionCol = col;
            _completionPopup.ShowItems(editor.GetCaretScreenPosition(), editor.GetCaretLineTopScreenY(), res.Items);
        }

        private static void SortCompletionsByPrefix(List<CompletionItem> items, string prefix)
        {
            if (items == null || items.Count <= 1) return;
            bool usePrefix = prefix != null && prefix.Length > 0;
            items.Sort((a, b) =>
            {
                string da = a.Display ?? "";
                string db = b.Display ?? "";
                if (usePrefix)
                {
                    bool sa = da.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
                    bool sb = db.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
                    if (sa != sb) return sa ? -1 : 1;
                }
                return string.Compare(da, db, StringComparison.OrdinalIgnoreCase);
            });
        }

        private bool ShouldAutoComplete(TextEditor editor)
        {
            int line = editor.CaretLine;
            if (line < 0 || line >= editor.Core.LineCount) return false;
            string text = editor.Core.GetLine(line);
            int col = editor.CaretCol;
            if (col <= 0 || col > text.Length) return false;
            string before = text.Substring(0, col).TrimEnd();
            if (before.Length == 0) return false;
            char last = before[before.Length - 1];
            if (last == '.') return true;
            if (char.IsLetterOrDigit(last) || last == '_') return true;
            return false;
        }

        private CompletionResult GetRoslynCompletions(string file, string text, int line, int col)
        {
            // Called on a background thread by ShowCompletion, so the (slow) Roslyn
            // compilation never blocks the UI thread / mouse cursor.
            if (_analyzerBusy) return null;
            try
            {
                _roslyn.UpdateFile(file, text);
                return _roslyn.GetCompletions(file, line, col);
            }
            catch { return null; }
        }

        private void ScheduleRoslynAnalysis(TextEditor editor, string fileName)
        {
            _analyzeTarget = editor;
            _analyzeFile = fileName;
            _analyzeTimer.Stop();
            _analyzeTimer.Start();
        }

        private void RunRoslynAnalysis()
        {
            if (_analyzeTarget == null) return;
            AnalyzeEditor(_analyzeTarget, _analyzeFile);
        }

        private void AnalyzeEditor(TextEditor ed, string file)
        {
            if (ed == null || file == null) return;
            string text = ed.Text;
            Task.Run(() =>
            {
                try
                {
                    _roslyn.UpdateFile(file, text);
                    var diags = _roslyn.GetDiagnostics(file);
                    var mapped = new List<TextEditor.EditorDiagnostic>(diags.Count);
                    for (int i = 0; i < diags.Count; i++)
                    {
                        var d = diags[i];
                        mapped.Add(new TextEditor.EditorDiagnostic
                        {
                            Line = d.Line, Column = d.Column, Length = d.Length,
                            IsError = d.IsError, Message = d.Message
                        });
                    }
                    lock (_diagLock)
                    {
                        if (mapped.Count > 0) _liveDiags[file] = mapped;
                        else if (_liveDiags.ContainsKey(file)) _liveDiags.Remove(file);
                    }
                    BeginInvoke(new Action(() =>
                    {
                        ed.SetDiagnostics(mapped);
                        RefreshErrorList();
                    }));
                }
                catch { }
            });
        }

        private void AnalyzeAllOpenDocuments()
        {
            if (_project == null) return;
            for (int i = 0; i < _docs.Count; i++)
            {
                if (_docs[i].Editor != null) AnalyzeEditor(_docs[i].Editor, _docs[i].FileName);
            }
        }

        private static bool SameCompletionItems(CompletionResult a, CompletionResult b)
        {
            if (a == null || b == null) return false;
            if (a.ReplaceLine != b.ReplaceLine || a.ReplaceCol != b.ReplaceCol || a.ReplaceLength != b.ReplaceLength) return false;
            if (a.Items.Count != b.Items.Count) return false;
            for (int i = 0; i < a.Items.Count; i++)
            {
                if (a.Items[i].Display != b.Items[i].Display) return false;
                if (a.Items[i].InsertText != b.Items[i].InsertText) return false;
                if (a.Items[i].Kind != b.Items[i].Kind) return false;
            }
            return true;
        }

        private void OnPopupAccepted(CompletionItem item)
        {
            OpenDoc doc = ActiveDoc;
            if (doc == null || item == null) return;
            TextEditor editor = doc.Editor;
            int line = editor.CaretLine;
            int col = editor.CaretCol;
            if (line < 0 || line >= editor.Core.LineCount) return;
            // Replace only the identifier fragment immediately before the caret.
            // We no longer trust the completion result's stored replace range, which
            // can be stale if the document changed between showing the popup and
            // accepting it (that previously caused later code to be swallowed).
            string lineText = editor.Core.GetLine(line);
            int start = col;
            while (start > 0 && (char.IsLetterOrDigit(lineText[start - 1]) || lineText[start - 1] == '_'))
                start--;
            editor.Core.SetSelection(line, start, line, col);
            editor.Core.InsertText(item.InsertText);
            _completionSuppressUntil = DateTime.Now.AddMilliseconds(500);
            _completionTimer.Stop();
            editor.FocusCaret();
        }

        private void ToggleBreakpointAtCaret()
        {
            TextEditor e = ActiveEditor;
            if (e == null) return;
            bool on = e.ToggleBreakpoint(e.CaretLine);
            _statusMsg.Text = on ? ("断点已设置在行 " + (e.CaretLine + 1)) : "断点已移除";
            e.Focus();
        }
    }
}

