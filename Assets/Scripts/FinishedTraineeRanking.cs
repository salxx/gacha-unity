using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public static class FinishedTraineeRanking
{
    private static readonly Dictionary<string, Color> RankColors = new Dictionary<string, Color>(StringComparer.Ordinal)
    {
        { "F", new Color32(71, 139, 223, 255) },
        { "F+", new Color32(49, 169, 214, 255) },
        { "E", new Color32(36, 185, 201, 255) },
        { "E+", new Color32(39, 185, 154, 255) },
        { "D", new Color32(85, 185, 78, 255) },
        { "D+", new Color32(157, 187, 53, 255) },
        { "C", new Color32(212, 198, 56, 255) },
        { "C+", new Color32(230, 165, 46, 255) },
        { "B", new Color32(239, 130, 53, 255) },
        { "B+", new Color32(241, 104, 56, 255) },
        { "A", new Color32(235, 81, 56, 255) },
        { "A+", new Color32(252, 90, 66, 255) },
        { "S", new Color32(255, 212, 71, 255) },
        { "S+", new Color32(255, 233, 163, 255) },
        { "SS", new Color32(199, 125, 255, 255) },
        { "SS+", new Color32(255, 113, 200, 255) }
    };

    private static readonly Dictionary<TMP_FontAsset, Dictionary<string, Material>> RankOutlineMaterials =
        new Dictionary<TMP_FontAsset, Dictionary<string, Material>>();

    public readonly struct Threshold
    {
        public readonly string rank;
        public readonly int minimumScore;

        public Threshold(string rank, int minimumScore)
        {
            this.rank = rank;
            this.minimumScore = minimumScore;
        }
    }

    private static readonly Threshold[] DefaultThresholds =
    {
        new Threshold("F", 0),
        new Threshold("F+", 1150),
        new Threshold("E", 1200),
        new Threshold("E+", 1250),
        new Threshold("D", 1300),
        new Threshold("D+", 1350),
        new Threshold("C", 1400),
        new Threshold("C+", 1450),
        new Threshold("B", 1500),
        new Threshold("B+", 1600),
        new Threshold("A", 1700),
        new Threshold("A+", 1800),
        new Threshold("S", 1900),
        new Threshold("S+", 2000),
        new Threshold("SS", 2100),
        new Threshold("SS+", 2200)
    };

    public static bool TryGetRankColor(string rank, out Color color)
    {
        string normalized = rank?.Trim().ToUpperInvariant();
        return RankColors.TryGetValue(normalized ?? string.Empty, out color);
    }

    public static string FormatRank(string rank)
    {
        if (!TryGetRankColor(rank, out Color color))
        {
            Debug.LogWarning($"Cannot color unsupported rank '{rank}'.");
            return rank ?? string.Empty;
        }

        string normalized = rank.Trim().ToUpperInvariant();
        return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}><b>{normalized}</b></color>";
    }

    public static void ApplyRankOutline(TMP_Text text, string rank)
    {
        if (text == null)
        {
            Debug.LogError("Cannot apply a rank outline to a missing text component.");
            return;
        }
        if (!TryGetRankColor(rank, out Color color))
        {
            Debug.LogWarning($"Cannot apply an outline to unsupported rank '{rank}'.", text);
            return;
        }

        TMP_FontAsset font = text.font;
        Material baseMaterial = font != null ? font.material : null;
        if (baseMaterial == null || !baseMaterial.HasProperty("_OutlineColor")
            || !baseMaterial.HasProperty("_OutlineWidth"))
        {
            Debug.LogWarning("The rank text font does not support a TextMeshPro outline.", text);
            return;
        }

        string normalized = rank.Trim().ToUpperInvariant();
        if (!RankOutlineMaterials.TryGetValue(font, out Dictionary<string, Material> materials))
        {
            materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            RankOutlineMaterials.Add(font, materials);
        }
        if (!materials.TryGetValue(normalized, out Material outlineMaterial))
        {
            outlineMaterial = new Material(baseMaterial)
            {
                name = $"{baseMaterial.name} {normalized} Rank Outline"
            };
            outlineMaterial.EnableKeyword("OUTLINE_ON");
            outlineMaterial.SetFloat("_OutlineWidth", 0.12f);
            outlineMaterial.SetColor("_OutlineColor", new Color(
                color.r * 0.28f, color.g * 0.28f, color.b * 0.28f, 1f));
            materials.Add(normalized, outlineMaterial);
        }

        text.fontSharedMaterial = outlineMaterial;
    }

    public static string GetRank(int score, IReadOnlyList<Threshold> thresholds = null)
    {
        if (score < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(score), "Score cannot be negative.");
        }

        thresholds = thresholds ?? DefaultThresholds;
        if (thresholds.Count == 0 || thresholds[0].minimumScore != 0)
        {
            throw new ArgumentException("Rank thresholds must start at zero.", nameof(thresholds));
        }

        string rank = null;
        for (int i = 0; i < thresholds.Count; i++)
        {
            Threshold threshold = thresholds[i];
            if (string.IsNullOrWhiteSpace(threshold.rank)
                || (i > 0 && threshold.minimumScore <= thresholds[i - 1].minimumScore))
            {
                throw new ArgumentException("Rank thresholds must have names and increasing minimum scores.",
                    nameof(thresholds));
            }
            if (score >= threshold.minimumScore)
            {
                rank = threshold.rank;
            }
        }
        return rank;
    }
}
