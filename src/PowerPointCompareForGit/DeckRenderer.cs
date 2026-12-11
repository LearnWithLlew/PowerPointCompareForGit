namespace PowerPointCompareForGit;

internal sealed class DeckRenderer(ISlideRenderer renderer)
{
    // Renders every slide of the deck and stacks them into one PNG at outputPath.
    // The PNG is written to a temp file first, so a failed render never leaves a half-written preview in the cache.
    internal void Render(string deckPath, string outputPath)
        => InWorkFolder(work =>
        {
            var slideCount = SlideSplitter.CountSlides(deckPath);
            if (slideCount == 0)
            {
                throw new InvalidOperationException($"{deckPath} has no slides.");
            }

            var slides = renderer.RenderSlides(deckPath, Enumerable.Range(1, slideCount).ToList(), work);
            SaveInto(SlideStitcher.Stitch(slides), outputPath, work);
        });

    // Renders the range of slides and stacks them into one PNG at outputPath, with bands showing the real slide numbers.
    internal void RenderRange(string deckPath, PageRange pages, string outputPath)
        => InWorkFolder(work =>
        {
            var slides = renderer.RenderSlides(deckPath, pages.Pages, work);
            SaveInto(SlideStitcher.Stitch(slides, pages.First), outputPath, work);
        });

    // Renders each of the given slides to its own PNG, with no band. The file name carries the slide number.
    internal void RenderPages(string deckPath, IReadOnlyList<int> pages, Func<int, string> outputPathFor)
        => InWorkFolder(work =>
        {
            var slides = renderer.RenderSlides(deckPath, pages, work);
            for (var i = 0; i < pages.Count; i++)
            {
                SaveInto(slides[i], outputPathFor(pages[i]), work);
            }
        });

    // Renders only the slides in the rows, and writes two PNGs of the same size whose rows sit level.
    internal void RenderAligned(DeckPair deckPair, IReadOnlyList<SlideRow> rows, PreviewPair previewPair)
        => InWorkFolder(work =>
        {
            var left = RenderNumbered(deckPair.LeftDeck, rows.Select(row => row.Left), Directory.CreateDirectory(Path.Combine(work, "left")).FullName);
            var right = RenderNumbered(deckPair.RightDeck, rows.Select(row => row.Right), Directory.CreateDirectory(Path.Combine(work, "right")).FullName);
            var (leftImage, rightImage) = SlideStitcher.StitchAligned(rows.Select(row => (Find(left, row.Left), Find(right, row.Right))).ToList());
            SaveInto(leftImage, previewPair.LeftOutput, work);
            SaveInto(rightImage, previewPair.RightOutput, work);
        });

    private Dictionary<int, RgbaImage> RenderNumbered(string deckPath, IEnumerable<int?> slideNumbers, string work)
    {
        var wanted = slideNumbers.OfType<int>().ToList();
        return wanted.Count == 0
            ? []
            : wanted.Zip(renderer.RenderSlides(deckPath, wanted, work)).ToDictionary(pair => pair.First, pair => pair.Second);
    }

    private static NumberedSlide? Find(Dictionary<int, RgbaImage> slides, int? slideNumber)
        => slideNumber is { } number ? new NumberedSlide(number, slides[number]) : null;

    private static void InWorkFolder(Action<string> action)
    {
        var work = Directory.CreateTempSubdirectory("pptx-render-");
        try
        {
            action(work.FullName);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static void SaveInto(RgbaImage image, string outputPath, string work)
    {
        var temporary = Path.Combine(work, "output.png");
        image.SavePng(temporary);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        File.Move(temporary, outputPath, overwrite: true);
    }
}

public record PreviewPair(string LeftOutput, string RightOutput);

public record DeckPair(string LeftDeck, string RightDeck);
