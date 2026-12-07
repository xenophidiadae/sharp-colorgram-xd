namespace Colorgram;

/// <summary>Palettes adapted from the same extracted image colors for light and dark surfaces.</summary>
public sealed record ThemePalettes(ExtractedColor[] Light, ExtractedColor[] Dark);
