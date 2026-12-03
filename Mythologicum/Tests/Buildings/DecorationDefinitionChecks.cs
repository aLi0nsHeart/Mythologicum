using System;
using System.Collections.Generic;
using Mythologicum;
using UnityEngine;

public static class DecorationDefinitionChecks
{
    private static int checks;
    private static void Check(bool value, string reason) { checks++; if (!value) throw new Exception(reason); }
    public static void Main()
    {
        var defaults = DecorationDefinition.Defaults();
        Check(defaults.Length == 2, "The initial decoration catalogue offers a sign and a streetlamp.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in defaults)
        {
            Check(!string.IsNullOrWhiteSpace(item.id) && ids.Add(item.id), "Every initial decoration has a unique persistent identifier.");
            Check(item.displayName.StartsWith("decoration.", StringComparison.Ordinal), "Decoration names use localization identifiers.");
            Check(item.constructionCost > 0 && item.height > 0 && item.visualPrefab == null,
                "Initial decorations have editable purchase prices and usable procedural artwork.");
        }
        Check(ids.Contains("wooden-sign") && ids.Contains("streetlamp"), "The initial stock uses the documented stable save identifiers.");
        var copy = defaults[0].Copy(); copy.constructionCost = 321;
        Check(!ReferenceEquals(copy, defaults[0]) && defaults[0].constructionCost != copy.constructionCost,
            "Editing runtime decoration tuning does not mutate the source definition.");
        copy.constructionCost = float.NaN; copy.height = float.PositiveInfinity;
        copy.visualScale = new Vector3(float.NaN, -4, float.NegativeInfinity);
        copy.colliderSize = new Vector3(0, float.NaN, -9); copy.visualYaw = float.NaN;
        copy.emissionIntensity = float.PositiveInfinity; copy.visualKind = (DecorationVisualKind)999;
        copy.frameColor = new Color(float.NaN, -2, 4, float.PositiveInfinity);
        copy.Validate();
        Check(copy.constructionCost == 0 && copy.height > 0, "Invalid manually edited prices and dimensions become safe finite values.");
        Check(copy.visualScale.x > 0 && copy.visualScale.y > 0 && copy.visualScale.z > 0,
            "Invalid artwork scales cannot create inverted or missing geometry.");
        Check(copy.colliderSize.x > 0 && copy.colliderSize.y > 0 && copy.colliderSize.z > 0,
            "Invalid collider values cannot create negative or undefined collision volumes.");
        Check(copy.visualYaw == 0 && copy.emissionIntensity == 0 && copy.visualKind == DecorationVisualKind.WoodenSign,
            "Undefined visual values fall back to a safe renderable sign.");
        Check(copy.frameColor.r == 0 && copy.frameColor.g == 0 && copy.frameColor.b == 1 && copy.frameColor.a == 0,
            "Edited colors cannot send non-finite values into materials.");
        copy.visualYaw = -90; copy.Validate();
        Check(copy.visualYaw == 270, "Artwork orientation preserves equivalent negative angles.");
        Check(DecorationConstruction.NormalizeRotation(-1) == 3 && DecorationConstruction.NormalizeRotation(5) == 1,
            "Construction quarter-turn orientation has one stable value for saving.");
        var freshDefaults = DecorationDefinition.Defaults();
        Check(!ReferenceEquals(defaults[0], freshDefaults[0]) && freshDefaults[0].constructionCost == 20,
            "Default entries are independent between parks and validation fixtures.");
        Console.WriteLine("PASS: " + checks + " decoration catalogue, designer-value validation and persistent rotation checks.");
    }
}
