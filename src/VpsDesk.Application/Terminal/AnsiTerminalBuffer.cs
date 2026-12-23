using System.Globalization;
using System.Text;

namespace VpsDesk.Application.Terminal;

public enum AnsiColorKind : byte { Default, Index, Rgb }

/// <summary>Color tal como lo pide el servidor: el predeterminado, uno de la tabla de 256 o uno RGB.</summary>
public readonly record struct AnsiColor(AnsiColorKind Kind, int Value)
{
    public static AnsiColor Default => default;
    public static AnsiColor Index(int index) => new(AnsiColorKind.Index, Math.Clamp(index, 0, 255));
    public static AnsiColor Rgb(int r, int g, int b)
        => new(AnsiColorKind.Rgb, (Math.Clamp(r, 0, 255) << 16) | (Math.Clamp(g, 0, 255) << 8) | Math.Clamp(b, 0, 255));
}

public readonly record struct AnsiStyle(
    AnsiColor Foreground,
    AnsiColor Background,
    bool Bold = false,
    bool Dim = false,
    bool Underline = false,
    bool Inverse = false);

/// <summary>Tramo de una línea con un mismo estilo.</summary>
public readonly record struct AnsiRun(string Text, AnsiStyle Style);

/// <summary>
/// Salida de una terminal remota como líneas con estilo. Entiende lo que usa una consola de líneas:
/// colores (SGR), retorno de carro, retroceso, borrar línea o pantalla y subir/bajar el cursor (barras de
/// progreso). No es un emulador de pantalla completa: el resto de secuencias se descarta sin imprimirse.
/// Los trozos pueden llegar cortados por la mitad de una secuencia.
/// </summary>
public sealed class AnsiTerminalBuffer
{
    private const char Escape = '\u001b';
    private const int MaxColumns = 4000;
    private const int MaxPending = 4096;

    private sealed class Line
    {
        public readonly List<char> Chars = [];
        public readonly List<AnsiStyle> Styles = [];

        public void Truncate(int length)
        {
            if (length >= Chars.Count) return;
            Chars.RemoveRange(length, Chars.Count - length);
            Styles.RemoveRange(length, Styles.Count - length);
        }
    }

    private readonly List<Line> _lines = [new()];
    private string _pending = string.Empty;
    private AnsiStyle _style;
    private int _row;
    private int _column;
    private int _maxLines = 5000;
    private long _removed;

    public int MaxLines
    {
        get => _maxLines;
        set
        {
            _maxLines = Math.Max(1, value);
            Trim();
        }
    }

    public int LineCount => _lines.Count;

    /// <summary>
    /// Marca estable de la línea donde está el cursor. Sigue siendo válida aunque se recorten
    /// líneas antiguas o se limpie la salida; sirve para recortar luego «lo que salió desde aquí».
    /// </summary>
    public long CurrentLineMark => _removed + _row;

    public bool IsEmpty => _lines.Count == 1 && _lines[0].Chars.Count == 0;

    public void Clear()
    {
        _removed += _lines.Count;
        _lines.Clear();
        _lines.Add(new Line());
        _row = 0;
        _column = 0;
        _pending = string.Empty;
        _style = default;
    }

    public void Append(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (_pending.Length > 0)
        {
            text = _pending + text;
            _pending = string.Empty;
        }

        var index = 0;
        while (index < text.Length)
        {
            var c = text[index];
            if (c == Escape)
            {
                var consumed = ReadEscape(text, index);
                if (consumed == 0)
                {
                    // Secuencia incompleta: se espera al siguiente trozo (salvo que sea basura interminable).
                    if (text.Length - index <= MaxPending) _pending = text[index..];
                    break;
                }

                index += consumed;
                continue;
            }

            switch (c)
            {
                case '\r':
                    _column = 0;
                    break;
                case '\n':
                    MoveDown(1);
                    _column = 0;
                    break;
                case '\b':
                    _column = Math.Max(0, _column - 1);
                    break;
                case '\t':
                    var next = (_column / 8 + 1) * 8;
                    while (_column < next) Put(' ');
                    break;
                default:
                    if (!char.IsControl(c)) Put(c);
                    break;
            }

            index++;
        }

        Trim();
    }

    public IReadOnlyList<AnsiRun> Runs(int lineIndex)
    {
        var line = _lines[lineIndex];
        var runs = new List<AnsiRun>();
        var start = 0;
        for (var i = 1; i <= line.Chars.Count; i++)
        {
            if (i < line.Chars.Count && line.Styles[i] == line.Styles[start]) continue;
            var text = new string(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(line.Chars)[start..i]);
            runs.Add(new AnsiRun(text, line.Styles[start]));
            start = i;
        }

        return runs;
    }

    public string ToPlainText()
    {
        var builder = new StringBuilder();
        for (var i = 0; i < _lines.Count; i++)
        {
            if (i > 0) builder.Append('\n');
            builder.Append(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_lines[i].Chars));
        }

        return builder.ToString();
    }

    /// <summary>Texto desde la línea marcada por <see cref="CurrentLineMark"/> hasta el final (si la marca ya se recortó, desde la primera línea que queda).</summary>
    public string ToPlainTextFrom(long mark)
    {
        var start = (int)Math.Clamp(mark - _removed, 0, _lines.Count);
        var builder = new StringBuilder();
        for (var i = start; i < _lines.Count; i++)
        {
            if (i > start) builder.Append('\n');
            builder.Append(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_lines[i].Chars));
        }

        return builder.ToString();
    }

    private void Put(char c)
    {
        if (_column >= MaxColumns) return;
        var line = _lines[_row];
        while (line.Chars.Count < _column)
        {
            line.Chars.Add(' ');
            line.Styles.Add(default);
        }

        if (_column < line.Chars.Count)
        {
            line.Chars[_column] = c;
            line.Styles[_column] = _style;
        }
        else
        {
            line.Chars.Add(c);
            line.Styles.Add(_style);
        }

        _column++;
    }

    private void MoveDown(int count)
    {
        for (var i = 0; i < count; i++)
        {
            _row++;
            if (_row >= _lines.Count) _lines.Add(new Line());
        }
    }

    private void Trim()
    {
        var excess = _lines.Count - _maxLines;
        if (excess <= 0) return;
        _lines.RemoveRange(0, excess);
        _removed += excess;
        _row = Math.Max(0, _row - excess);
    }

    /// <summary>Procesa la secuencia que empieza en <paramref name="start"/>; devuelve cuánto ocupa o 0 si falta texto.</summary>
    private int ReadEscape(string text, int start)
    {
        if (start + 1 >= text.Length) return 0;

        switch (text[start + 1])
        {
            case '[':
                for (var i = start + 2; i < text.Length; i++)
                {
                    var c = text[i];
                    if (c is >= '@' and <= '~')
                    {
                        ApplyCsi(text[(start + 2)..i], c);
                        return i - start + 1;
                    }

                    // Un carácter de control dentro de la secuencia: está rota, se descarta solo el inicio.
                    if (c < ' ') return i - start;
                }

                return 0;

            case ']': // título de ventana y similares: termina en BEL o ESC \
                for (var i = start + 2; i < text.Length; i++)
                {
                    if (text[i] == '\a') return i - start + 1;
                    if (text[i] == Escape && i + 1 < text.Length && text[i + 1] == '\\') return i - start + 2;
                }

                return 0;

            case '(' or ')' or '#':
                return start + 2 < text.Length ? 3 : 0;

            default:
                return 2;
        }
    }

    private void ApplyCsi(string parameters, char command)
    {
        // Modos privados (ESC[?2004h…): no afectan al texto.
        if (parameters.Length > 0 && parameters[0] is '?' or '>' or '=' or '<') return;

        var values = parameters.Split(';', ':')
            .Select(x => int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .ToArray();
        var first = values[0];
        var count = Math.Clamp(first, 1, 500);

        switch (command)
        {
            case 'm':
                ApplyStyle(values);
                break;
            case 'A':
                _row = Math.Max(0, _row - count);
                break;
            case 'B':
                MoveDown(count);
                break;
            case 'C':
                _column = Math.Min(MaxColumns, _column + count);
                break;
            case 'D':
                _column = Math.Max(0, _column - count);
                break;
            case 'G':
                _column = Math.Min(MaxColumns, count - 1);
                break;
            case 'H' or 'f':
                _column = 0;
                break;
            case 'K':
                var line = _lines[_row];
                if (first == 0) line.Truncate(_column);
                else if (first == 2) line.Truncate(0);
                else
                {
                    for (var i = 0; i < Math.Min(_column + 1, line.Chars.Count); i++) line.Chars[i] = ' ';
                }

                break;
            case 'J':
                if (first is 2 or 3)
                {
                    var style = _style;
                    Clear();
                    _style = style;
                }
                else if (first == 0)
                {
                    _lines[_row].Truncate(_column);
                    if (_row + 1 < _lines.Count) _lines.RemoveRange(_row + 1, _lines.Count - _row - 1);
                }

                break;
            case 'P':
                var target = _lines[_row];
                if (_column < target.Chars.Count)
                {
                    var remove = Math.Min(count, target.Chars.Count - _column);
                    target.Chars.RemoveRange(_column, remove);
                    target.Styles.RemoveRange(_column, remove);
                }

                break;
        }
    }

    private void ApplyStyle(int[] values)
    {
        for (var i = 0; i < values.Length; i++)
        {
            var code = values[i];
            switch (code)
            {
                case 0: _style = default; break;
                case 1: _style = _style with { Bold = true }; break;
                case 2: _style = _style with { Dim = true }; break;
                case 4: _style = _style with { Underline = true }; break;
                case 7: _style = _style with { Inverse = true }; break;
                case 22: _style = _style with { Bold = false, Dim = false }; break;
                case 24: _style = _style with { Underline = false }; break;
                case 27: _style = _style with { Inverse = false }; break;
                case >= 30 and <= 37: _style = _style with { Foreground = AnsiColor.Index(code - 30) }; break;
                case 39: _style = _style with { Foreground = AnsiColor.Default }; break;
                case >= 40 and <= 47: _style = _style with { Background = AnsiColor.Index(code - 40) }; break;
                case 49: _style = _style with { Background = AnsiColor.Default }; break;
                case >= 90 and <= 97: _style = _style with { Foreground = AnsiColor.Index(code - 90 + 8) }; break;
                case >= 100 and <= 107: _style = _style with { Background = AnsiColor.Index(code - 100 + 8) }; break;
                case 38 or 48:
                    AnsiColor color;
                    if (i + 2 < values.Length && values[i + 1] == 5)
                    {
                        color = AnsiColor.Index(values[i + 2]);
                        i += 2;
                    }
                    else if (i + 4 < values.Length && values[i + 1] == 2)
                    {
                        color = AnsiColor.Rgb(values[i + 2], values[i + 3], values[i + 4]);
                        i += 4;
                    }
                    else
                    {
                        return;
                    }

                    _style = code == 38 ? _style with { Foreground = color } : _style with { Background = color };
                    break;
            }
        }
    }
}
