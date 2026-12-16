using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;
using IronPython.Hosting;
using Microsoft.Scripting;
using Microsoft.Scripting.Hosting;

namespace CcDataGridKit.Demo
{
    /// <summary>
    /// Runs IronPython scripts on a background thread. Scripts change data through
    /// <c>with grid.BeginTransaction() as tx:</c>; the grid shows a busy overlay with a Cancel button and the
    /// transaction rolls back automatically when the script fails or does not call <c>tx.Commit()</c>.
    /// </summary>
    public sealed class ScriptRunner
    {
        public const string SampleScript =
@"# Variables: grid (CcDataGrid), rows (all rows in source order), visible (visible rows in view order)
# Rows are SampleRow objects (POCO mode) or CcDynamicRow objects (dynamic mode); tx.Get / tx.Set work for both.
# Leaving the 'with' block without tx.Commit() rolls everything back.
import time

with grid.BeginTransaction() as tx:
    n = visible.Count
    for i in range(n):
        if tx.IsCancellationRequested:
            print('cancelled at row %d' % i)
            break
        row = visible[i]
        tx.Set(row, 'Quantity', tx.Get(row, 'Quantity') + 1)
        if i % 10000 == 0:
            tx.ReportProgress(float(i) / n, 'Updating %d / %d' % (i, n))
    else:
        tx.Commit()
        print('updated %d rows (one undo step)' % n)
";

        private readonly ScriptEngine _engine;
        private readonly Dispatcher _dispatcher;

        public ScriptRunner(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            _engine = Python.CreateEngine();
        }

        public bool IsRunning { get; private set; }

        /// <summary>Runs <paramref name="code"/> with the given variables; output lines are delivered on the UI thread.</summary>
        public async Task<TimeSpan> RunAsync(string code, IDictionary<string, object> variables, Action<string> output)
        {
            if (IsRunning)
            {
                throw new InvalidOperationException("A script is already running.");
            }
            IsRunning = true;
            DispatcherWriter writer = new DispatcherWriter(_dispatcher, output);
            WriterStream stream = new WriterStream(writer);
            _engine.Runtime.IO.SetOutput(stream, writer);
            _engine.Runtime.IO.SetErrorOutput(stream, writer);
            ScriptScope scope = _engine.CreateScope();
            foreach (KeyValuePair<string, object> kv in variables)
            {
                scope.SetVariable(kv.Key, kv.Value);
            }
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                await Task.Run(() =>
                {
                    ScriptSource source = _engine.CreateScriptSourceFromString(code, SourceCodeKind.File);
                    source.Execute(scope);
                });
            }
            catch (Exception ex)
            {
                ExceptionOperations eo = _engine.GetService<ExceptionOperations>();
                output("Error: " + eo.FormatException(ex));
            }
            finally
            {
                writer.Flush();
                IsRunning = false;
            }
            return sw.Elapsed;
        }

        /// <summary>IronPython's print writes UTF-8 bytes to the stream; forward them to the text writer.</summary>
        private sealed class WriterStream : Stream
        {
            private readonly TextWriter _writer;
            private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();

            public WriterStream(TextWriter writer)
            {
                _writer = writer;
            }

            public override bool CanRead
            {
                get { return false; }
            }

            public override bool CanSeek
            {
                get { return false; }
            }

            public override bool CanWrite
            {
                get { return true; }
            }

            public override long Length
            {
                get { throw new NotSupportedException(); }
            }

            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                char[] chars = new char[_decoder.GetCharCount(buffer, offset, count)];
                int n = _decoder.GetChars(buffer, offset, count, chars, 0);
                _writer.Write(chars, 0, n);
            }

            public override void Flush()
            {
                _writer.Flush();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }
        }

        private sealed class DispatcherWriter : TextWriter
        {
            private readonly Dispatcher _dispatcher;
            private readonly Action<string> _output;
            private readonly StringBuilder _line = new StringBuilder();

            public DispatcherWriter(Dispatcher dispatcher, Action<string> output)
            {
                _dispatcher = dispatcher;
                _output = output;
            }

            public override Encoding Encoding
            {
                get { return Encoding.UTF8; }
            }

            public override void Write(char value)
            {
                if (value == '\n')
                {
                    Flush();
                }
                else if (value != '\r')
                {
                    _line.Append(value);
                }
            }

            public override void Flush()
            {
                if (_line.Length == 0)
                {
                    return;
                }
                string text = _line.ToString();
                _line.Clear();
                _dispatcher.BeginInvoke(_output, text);
            }
        }
    }
}
