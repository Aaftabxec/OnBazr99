namespace OnBazr.Application.Sites;

public enum Layout { Centered, Split, Banner, Minimal, Cards }

public sealed record Theme(
    string Id, string CategorySlug, string Name, string Bg, string Surface, string Ink, string Accent,
    bool Serif, Layout Layout)
{
    public string AccentInk => Luminance(Accent) > 0.55 ? "#111111" : "#ffffff";
    public string Muted => Luminance(Bg) < 0.3 ? "#b9b2a6" : "#5f6670";
    public string Font => Serif
        ? "Georgia, 'Times New Roman', serif"
        : "system-ui, 'Segoe UI', Roboto, sans-serif";

    private static double Luminance(string hex)
    {
        double C(int i) { var v = Convert.ToInt32(hex.Substring(1 + i * 2, 2), 16) / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * C(0) + 0.7152 * C(1) + 0.0722 * C(2);
    }
}

/// <summary>25 templates: five per launch category. They share one structure and form; only styling differs.</summary>
public static class TemplateCatalog
{
    public static readonly IReadOnlyList<Theme> All =
    [
        new("perfume-1", "perfume", "Oud Night", "#14110f", "#1f1a17", "#f3ead9", "#c9a24b", true, Layout.Centered),
        new("perfume-2", "perfume", "Rose Garden", "#fff5f7", "#ffffff", "#3b1f2b", "#b83a68", true, Layout.Split),
        new("perfume-3", "perfume", "Amber Glass", "#fbf3e4", "#ffffff", "#2b2118", "#b8742a", false, Layout.Banner),
        new("perfume-4", "perfume", "Musk White", "#ffffff", "#f6f6f4", "#1c1c1c", "#1c1c1c", false, Layout.Minimal),
        new("perfume-5", "perfume", "Saffron", "#fff8ea", "#ffffff", "#3a2a0f", "#e08a00", true, Layout.Cards),

        new("islamic-gifts-1", "islamic-gifts", "Emerald Crescent", "#f3faf6", "#ffffff", "#12332a", "#0f7a5a", true, Layout.Centered),
        new("islamic-gifts-2", "islamic-gifts", "Midnight Mihrab", "#0f1b2d", "#172740", "#eef3fa", "#d8b45a", true, Layout.Split),
        new("islamic-gifts-3", "islamic-gifts", "Sand Dune", "#f8f1e3", "#ffffff", "#3b2f1c", "#a8742c", false, Layout.Banner),
        new("islamic-gifts-4", "islamic-gifts", "Pearl", "#ffffff", "#f2f6f4", "#1b2a25", "#2f6f5e", false, Layout.Minimal),
        new("islamic-gifts-5", "islamic-gifts", "Teal Tile", "#eef8f8", "#ffffff", "#0f3036", "#12808a", false, Layout.Cards),

        new("fashion-1", "fashion", "Runway", "#ffffff", "#f4f4f4", "#111111", "#111111", false, Layout.Banner),
        new("fashion-2", "fashion", "Blush", "#fff1f3", "#ffffff", "#3a1d24", "#e0546f", false, Layout.Split),
        new("fashion-3", "fashion", "Indigo Loom", "#eef1fb", "#ffffff", "#1b2142", "#3b4cc0", true, Layout.Centered),
        new("fashion-4", "fashion", "Terracotta", "#fbefe6", "#ffffff", "#3b2218", "#c2552b", false, Layout.Cards),
        new("fashion-5", "fashion", "Mono", "#f2f2f2", "#ffffff", "#202020", "#6b6b6b", false, Layout.Minimal),

        new("food-1", "food", "Spice Market", "#fff4e8", "#ffffff", "#3a1a0b", "#d2461a", false, Layout.Banner),
        new("food-2", "food", "Green Leaf", "#f2faee", "#ffffff", "#1d3318", "#3c8a2b", false, Layout.Cards),
        new("food-3", "food", "Chai Stall", "#f7ede2", "#ffffff", "#33200f", "#9a5b25", true, Layout.Centered),
        new("food-4", "food", "Night Kitchen", "#17130f", "#221c16", "#f6ecdf", "#ff9a3c", false, Layout.Split),
        new("food-5", "food", "Clean Plate", "#ffffff", "#f6f6f2", "#1e1e1e", "#e0a800", false, Layout.Minimal),

        new("services-1", "services", "Trust Blue", "#f1f6fc", "#ffffff", "#12263f", "#1769c7", false, Layout.Banner),
        new("services-2", "services", "Calm Sage", "#f1f6f1", "#ffffff", "#1d2c22", "#4b8a63", false, Layout.Split),
        new("services-3", "services", "Slate", "#eceff2", "#ffffff", "#1c232b", "#394a5b", false, Layout.Centered),
        new("services-4", "services", "Warm Care", "#fdf3ec", "#ffffff", "#3a2417", "#e07a3a", false, Layout.Cards),
        new("services-5", "services", "Plain", "#ffffff", "#f5f6f7", "#1d1d1d", "#0b6b5c", false, Layout.Minimal),
    ];

    public static Theme? Find(string? id) => All.FirstOrDefault(t => t.Id == id);

    public static IEnumerable<TemplateInfo> List() =>
        All.Select(t => new TemplateInfo(t.Id, t.CategorySlug, t.Name, t.Layout.ToString(), t.Accent, t.Bg,
            t.Surface, t.Ink, t.AccentInk, t.Serif));
}
