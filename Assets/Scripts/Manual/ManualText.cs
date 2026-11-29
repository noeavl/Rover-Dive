using System.Collections.Generic;
using System.Text;

/// <summary>
/// Ajuste de línea del manual sin motor de texto: <c>TextMesh</c> no parte líneas solo, así que el
/// cuerpo de cada hoja se corta por palabras antes de asignarlo. Nunca parte una palabra (una palabra
/// larga se queda sola en su línea) y conserva las líneas vacías que separen párrafos.
/// </summary>
public static class ManualText
{
    /// <summary>Corta <paramref name="body"/> en líneas de como mucho <paramref name="maxCharsPerLine"/> caracteres.</summary>
    public static string[] Wrap(string body, int maxCharsPerLine)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(body))
        {
            return new[] { string.Empty };
        }

        int width = maxCharsPerLine < 1 ? 1 : maxCharsPerLine;
        string[] paragraphs = body.Replace("\r\n", "\n").Split('\n');

        foreach (string paragraph in paragraphs)
        {
            if (paragraph.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }

            var current = new StringBuilder();
            foreach (string word in paragraph.Split(' '))
            {
                if (word.Length == 0)
                {
                    continue;
                }

                if (current.Length == 0)
                {
                    current.Append(word);
                }
                else if (current.Length + 1 + word.Length <= width)
                {
                    current.Append(' ').Append(word);
                }
                else
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    current.Append(word);
                }
            }

            if (current.Length > 0)
            {
                lines.Add(current.ToString());
            }
        }

        return lines.ToArray();
    }

    /// <summary>Longitud de la palabra más larga de <paramref name="body"/>.</summary>
    public static int LongestWord(string body)
    {
        int longest = 0;
        if (string.IsNullOrEmpty(body))
        {
            return longest;
        }

        foreach (string word in body.Replace("\n", " ").Split(' '))
        {
            if (word.Length > longest)
            {
                longest = word.Length;
            }
        }

        return longest;
    }
}