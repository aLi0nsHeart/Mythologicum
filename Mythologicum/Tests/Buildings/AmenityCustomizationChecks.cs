using System;
using System.Collections.Generic;
using Mythologicum;

public static class AmenityCustomizationChecks
{
    private static int checks;
    private static void Check(bool value, string reason) { checks++; if (!value) throw new Exception(reason); }
    private static void Equal(float expected, float actual, string reason)
        => Check(Math.Abs(expected - actual) < .0001f, reason + ": " + actual);

    public static void Main()
    {
        var profiles = AmenityCustomizationDefinition.CreateDefaultProfiles();
        var kinds = new HashSet<BuildingKind>(); int count = 0;
        foreach (var profile in profiles)
        {
            Check(kinds.Add(profile.kind), "Each amenity kind has one profile");
            Check(profile.priceStep > 0 && profile.minPrice >= 0 && profile.maxPrice >= profile.minPrice,
                "Default arrow prices have a usable step and range");
            var groups = new HashSet<string>(StringComparer.Ordinal);
            foreach (var group in profile.groups)
            {
                Check(groups.Add(group.id) && group.options.Length > 0, "Choice groups have stable unique IDs and a default");
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var option in group.options)
                {
                    count++; Check(ids.Add(option.id), "Options have unique stable save IDs within their group");
                    Check(option.unitCost >= 0 && option.satisfactionBonus >= 0 && option.restRecoveryMultiplier > 0,
                        "Shipped service choices have valid costs and effects");
                }
                var first = group.options[0];
                Check(first.unitCost == 0 && first.foodReliefBonus == 0 && first.satisfactionBonus == 0 && first.restRecoveryMultiplier == 1,
                    "Default selections preserve existing service balance and older saves");
            }
        }
        Check(profiles.Length == 6 && count == 17, "All intended amenity profiles and choices are present");
        var quote = AmenityServiceQuote.Neutral;
        var meal = new AmenityOption { unitCost = 1, foodReliefBonus = 10, satisfactionBonus = 2 };
        var side = new AmenityOption { unitCost = .75f, foodReliefBonus = 10, satisfactionBonus = 2 };
        quote.Include(meal); quote.Include(side);
        Equal(1.75f, quote.unitCost, "Meal and side costs add to one completed visit");
        Equal(20, quote.foodReliefBonus, "Meal and side hunger relief combine");
        Equal(4, quote.satisfactionBonus, "Meal and side satisfaction combine");
        Equal(1, quote.restRecoveryMultiplier, "Meal options do not accidentally stop resting");
        meal.unitCost = 50; meal.satisfactionBonus = 80; side.foodReliefBonus = -100;
        Equal(1.75f, quote.unitCost, "A previously quoted meal retains its original cost when the menu changes");
        Equal(4, quote.satisfactionBonus, "A previously quoted meal retains its satisfaction when data changes");
        Equal(20, quote.foodReliefBonus, "Snapshot effects are values rather than live option references");
        var rest = AmenityServiceQuote.Neutral;
        rest.Include(new AmenityOption { restRecoveryMultiplier = 1.25f });
        Equal(1.25f, rest.restRecoveryMultiplier, "Comfort choices change actual recovery rates");
        var third = AmenityServiceQuote.Neutral;
        third.Include(new AmenityOption { foodReliefBonus = 100 }); third.Include(new AmenityOption { foodReliefBonus = 100 });
        third.Include(new AmenityOption { foodReliefBonus = -100 });
        Equal(100, third.foodReliefBonus, "Combining optional groups does not discard earlier positive relief before the final meal clamp");
        foreach (float invalid in new[] { -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            var safe = AmenityServiceQuote.Neutral;
            safe.Include(new AmenityOption { unitCost = invalid, satisfactionBonus = invalid, foodReliefBonus = invalid,
                restRecoveryMultiplier = invalid });
            Equal(0, safe.unitCost, "Invalid catalogue costs cannot create invalid expenses");
            Equal(0, safe.satisfactionBonus, "Invalid satisfaction does not contaminate a quote");
            Check(!float.IsNaN(safe.foodReliefBonus) && !float.IsInfinity(safe.foodReliefBonus), "Invalid relief stays finite");
            Check(safe.restRecoveryMultiplier > 0 && !float.IsInfinity(safe.restRecoveryMultiplier), "Invalid recovery cannot strand a resting visitor");
        }
        var maximum = AmenityServiceQuote.Neutral;
        maximum.Include(new AmenityOption { unitCost = float.MaxValue, satisfactionBonus = float.MaxValue, restRecoveryMultiplier = float.MaxValue });
        maximum.Include(new AmenityOption { unitCost = float.MaxValue, satisfactionBonus = float.MaxValue, restRecoveryMultiplier = float.MaxValue });
        Check(maximum.unitCost == float.MaxValue && maximum.satisfactionBonus == float.MaxValue && maximum.restRecoveryMultiplier == float.MaxValue,
            "Large finite designer values saturate without overflowing finance or recovery");
        Console.WriteLine("PASS: " + checks + " amenity defaults, service effects and immutable quote checks.");
    }
}
