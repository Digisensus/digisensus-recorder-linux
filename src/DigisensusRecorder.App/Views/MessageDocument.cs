using System.Net;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public static partial class MessageDocument
{
    private const double BodySize = 14;
    private const double ListIndent = 26;
    private const double WidestPicture = 620;
    private static readonly HashSet<string> Dropped = new(StringComparer.OrdinalIgnoreCase) { "script", "style", "head", "title" };
    private static readonly HttpClient Pictures = new() { Timeout = TimeSpan.FromSeconds(30) };

    public static Control Of(BroadcastMessage message, Action<string> open)
    {
        var document = new StackPanel { Margin = new Thickness(36, 28, 36, 48) };
        document.Children.Add(new Paragraph(open)
        {
            Text = message.Title,
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 0, 0, 4),
        });
        document.Children.Add(new Paragraph(open)
        {
            Text = LocalCalendar.Current.WallClock(message.PublishedAt).ToString("D", System.Globalization.CultureInfo.CurrentCulture),
            FontSize = 12,
            Foreground = Palette.Brush("Tertiary"),
            Margin = new Thickness(0, 0, 0, 22),
        });
        new Builder(document, open).Add(message.Html);
        return document;
    }

    [GeneratedRegex(@"<(/?)([a-zA-Z][a-zA-Z0-9]*)([^>]*)>|<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Tag();

    [GeneratedRegex(@"(href|src|alt)\s*=\s*(""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase)]
    private static partial Regex Attribute();

    private sealed class Hyperlink(string? address) : Span
    {
        public string? Address { get; } = address;
    }

    private sealed class Paragraph : SelectableTextBlock
    {
        private readonly Action<string> open;

        public Paragraph(Action<string> open)
        {
            this.open = open;
            FontSize = BodySize;
            Foreground = Palette.Brush("Ink");
            TextWrapping = TextWrapping.Wrap;
            TextAlignment = TextAlignment.Start;
            SelectionBrush = Palette.Brush("Accent");
            SelectionForegroundBrush = Brushes.White;
            Inlines = [];
        }

        protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            Cursor = AddressAt(e.GetPosition(this)) is null ? Cursor.Default : new Cursor(StandardCursorType.Hand);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (e.InitialPressMouseButton != MouseButton.Left || SelectionStart != SelectionEnd) return;
            if (AddressAt(e.GetPosition(this)) is { } address) open(address);
        }

        private string? AddressAt(Point point)
        {
            var hit = TextLayout.HitTestPoint(point - new Point(Padding.Left, Padding.Top));
            if (!hit.IsInside || Inlines is not { } inlines) return null;
            var position = 0;
            foreach (var (length, address) in Pieces(inlines, null))
            {
                if (hit.TextPosition < position + length) return address;
                position += length;
            }
            return null;
        }

        private static IEnumerable<(int Length, string? Address)> Pieces(InlineCollection inlines, string? address)
        {
            foreach (var inline in inlines)
            {
                if (inline is not Span span)
                {
                    yield return (inline is Run run ? run.Text?.Length ?? 0 : 1, address);
                    continue;
                }
                foreach (var piece in Pieces(span.Inlines, span is Hyperlink link ? link.Address : address)) yield return piece;
            }
        }
    }

    private sealed class Builder(StackPanel document, Action<string> open)
    {
        private readonly Stack<(StackPanel Items, bool IsNumbered)> lists = new();
        private readonly Stack<Span> spans = new();
        private Paragraph? paragraph;
        private StackPanel? item;
        private string? dropping;

        public void Add(string html)
        {
            var position = 0;
            foreach (Match tag in Tag().Matches(html))
            {
                Text(html[position..tag.Index]);
                position = tag.Index + tag.Length;
                if (!tag.Groups[2].Success) continue;
                var name = tag.Groups[2].Value.ToLowerInvariant();
                if (tag.Groups[1].Value == "/") Close(name);
                else Open(name, tag.Groups[3].Value);
            }
            Text(html[position..]);
        }

        private void Open(string name, string attributes)
        {
            if (dropping is not null) return;
            if (Dropped.Contains(name))
            {
                dropping = name;
                return;
            }
            switch (name)
            {
                case "h1" or "h2" or "h3" or "h4":
                    Start(new Paragraph(open)
                    {
                        FontSize = name == "h1" ? 20 : name == "h2" ? 17 : 15,
                        FontWeight = FontWeight.Bold,
                        Margin = new Thickness(0, name == "h2" ? 24 : 20, 0, 8),
                    });
                    break;
                case "p" or "div":
                    Start(NewParagraph());
                    break;
                case "ul" or "ol":
                    paragraph = null;
                    var list = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
                    Blocks().Add(list);
                    lists.Push((list, name == "ol"));
                    break;
                case "li" when lists.Count > 0:
                    var (items, isNumbered) = lists.Peek();
                    item = new StackPanel();
                    var marker = new TextBlock
                    {
                        Text = isNumbered ? string.Create(System.Globalization.CultureInfo.CurrentCulture, $"{items.Children.Count + 1}.") : "•",
                        FontSize = BodySize,
                        Width = ListIndent,
                        TextAlignment = TextAlignment.Center,
                        Margin = new Thickness(0, 3, 0, 3),
                    };
                    DockPanel.SetDock(marker, Dock.Left);
                    items.Children.Add(new DockPanel { Children = { marker, item } });
                    paragraph = new Paragraph(open) { Margin = new Thickness(0, 3, 0, 3) };
                    item.Children.Add(paragraph);
                    break;
                case "strong" or "b":
                    Push(new Bold());
                    break;
                case "em" or "i":
                    Push(new Italic());
                    break;
                case "a":
                    Push(new Hyperlink(Value(attributes, "href") is { } address && IsAllowed(address) ? address : null)
                    {
                        Foreground = Palette.Brush("Accent"),
                        TextDecorations = TextDecorations.Underline,
                    });
                    break;
                case "br":
                    Inlines().Add(new LineBreak());
                    break;
                case "img":
                    Image(Value(attributes, "src"));
                    break;
            }
        }

        private void Close(string name)
        {
            if (dropping is not null)
            {
                if (dropping == name) dropping = null;
                return;
            }
            switch (name)
            {
                case "h1" or "h2" or "h3" or "h4" or "p" or "div":
                    paragraph = null;
                    spans.Clear();
                    break;
                case "ul" or "ol" when lists.Count > 0:
                    lists.Pop();
                    item = null;
                    paragraph = null;
                    break;
                case "li":
                    item = null;
                    paragraph = null;
                    spans.Clear();
                    break;
                case "strong" or "b" or "em" or "i" or "a" when spans.Count > 0:
                    spans.Pop();
                    break;
            }
        }

        private void Text(string raw)
        {
            if (dropping is not null || raw.Length == 0) return;
            var text = Regex.Replace(WebUtility.HtmlDecode(raw), @"\s+", " ");
            if (text.Trim().Length == 0 && (paragraph is null || paragraph.Inlines!.Count == 0)) return;
            var run = new Run(text);
            if (spans.Any(span => span is Hyperlink)) run.TextDecorations = TextDecorations.Underline;
            Inlines().Add(run);
        }

        private InlineCollection Inlines()
        {
            if (spans.Count > 0) return spans.Peek().Inlines;
            if (paragraph is null) Start(NewParagraph());
            return paragraph!.Inlines!;
        }

        private Avalonia.Controls.Controls Blocks() => (item ?? document).Children;

        private void Push(Span span)
        {
            Inlines().Add(span);
            spans.Push(span);
        }

        private void Start(Paragraph started)
        {
            spans.Clear();
            paragraph = started;
            Blocks().Add(started);
        }

        private Paragraph NewParagraph() => new(open) { Margin = new Thickness(0, 0, 0, 12), LineHeight = 22 };

        private void Image(string? source)
        {
            if (source is null || !Uri.TryCreate(source, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps) return;
            var picture = new Image
            {
                MaxWidth = WidestPicture,
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 12),
            };
            document.Children.Add(picture);
            paragraph = null;
            _ = ShowAsync(picture, address);
        }

        private static async Task ShowAsync(Image picture, Uri address)
        {
            try
            {
                var bytes = await Pictures.GetByteArrayAsync(address);
                var bitmap = await Task.Run(() => new Bitmap(new MemoryStream(bytes)));
                Dispatcher.UIThread.Post(() => picture.Source = bitmap);
            }
            catch (Exception error) when (error is HttpRequestException or IOException or OperationCanceledException or ArgumentException
                or InvalidOperationException or NotSupportedException)
            {
            }
        }

        private static string? Value(string attributes, string name)
        {
            foreach (Match attribute in Attribute().Matches(attributes))
            {
                if (!string.Equals(attribute.Groups[1].Value, name, StringComparison.OrdinalIgnoreCase)) continue;
                return WebUtility.HtmlDecode(attribute.Groups[3].Success ? attribute.Groups[3].Value : attribute.Groups[4].Value);
            }
            return null;
        }

        private static bool IsAllowed(string address) =>
            Uri.TryCreate(address, UriKind.Absolute, out var parsed) && parsed.Scheme is "http" or "https" or "mailto";
    }
}
