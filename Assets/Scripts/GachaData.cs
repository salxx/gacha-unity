using System;
using UnityEngine;

/// <summary>
/// Pull tiers as returned by the backend: 1 = Rare / 1 star (R), 2 = Super Rare / 2 stars (SR), 3 = SSR / 3 stars (SSR).
/// </summary>
public static class Tiers
{
    public const int Rare = 1;
    public const int SuperRare = 2;
    public const int SSR = 3;

    // Deprecated alias for backwards compatibility
    public const int Common = Rare;

    public static int Clamp(int tier) => Mathf.Clamp(tier, Rare, SSR);

    public static string ShortName(int tier) => Clamp(tier) switch
    {
        SuperRare => "SR",
        SSR => "SSR",
        _ => "R"
    };
}

/// <summary>
/// The 5 trainable traits. Also used for growth bonuses (in percent, e.g. 20 = +20%, -20 = -20%).
/// </summary>
[Serializable]
public class Traits
{
    public int power;   // raw damage
    public int agility; // attack speed / fire rate
    public int impact;  // armor penetration
    public int defense; // health and armor
    public int finesse; // skill trigger and dodge chance

    public int Total => power + agility + impact + defense + finesse;

    public override string ToString() =>
        $"POW {power} / AGI {agility} / IMP {impact} / DEF {defense} / FIN {finesse}";
}

/// <summary>
/// Positional affinity grades (S, A, B, C, D, E, F) for the 4 ranges:
/// front (Front Line), close (Close Range), mid (Mid Range), back (Back Line).
/// At least one position is A by default; S is only reachable through play.
/// </summary>
[Serializable]
public class PositionAffinity
{
    public string front = "F";
    public string close = "F";
    public string mid = "F";
    public string back = "F";

    // Index = rank: F (0) .. S (6)
    private static readonly string[] Grades = { "F", "E", "D", "C", "B", "A", "S" };

    public const string DefaultMax = "A";

    public static int Rank(string grade)
    {
        int index = Array.IndexOf(Grades, grade?.Trim().ToUpperInvariant());
        return index < 0 ? 0 : index;
    }

    public static string Grade(int rank) => Grades[Mathf.Clamp(rank, 0, Grades.Length - 1)];

    /// <summary>Highest grade a position can ever reach from its starting grade: E/F cap at B, D needs deep commitment for A/S.</summary>
    public static string Ceiling(string startGrade) => Rank(startGrade) <= Rank("E") ? "B" : "S";

    /// <summary>Default affinity is valid if no grade is S and at least one is A.</summary>
    public bool IsValidDefault()
    {
        int max = Mathf.Max(Mathf.Max(Rank(front), Rank(close)), Mathf.Max(Rank(mid), Rank(back)));
        return max == Rank(DefaultMax);
    }

    public override string ToString() => $"Front {front} / Close {close} / Mid {mid} / Back {back}";
}

/// <summary>
/// Unique character gear and its effect description.
/// </summary>
[Serializable]
public class GearData
{
    public string id;
    public string name;
    public string description;
}

[Serializable]
public class SkillDefinitionData
{
    public string id;
    public string family_id;
    public string name;
    public string[] lane_restrictions = Array.Empty<string>();
    public string[] trait_restrictions = Array.Empty<string>();
    public string[] scaling_traits = Array.Empty<string>();
    public bool trait_compatible;
    public string description;
    public int skill_point_cost;
    public int purchase_cost;
    public bool purchased;
}

[Serializable]
public class TrainingSkillsResponse
{
    public bool success;
    public SkillDefinitionData[] skills = Array.Empty<SkillDefinitionData>();
}

[Serializable]
public class SkillCatalogResponse
{
    public bool success;
    public SkillDefinitionData[] skills = Array.Empty<SkillDefinitionData>();
}

[Serializable]
public class TrainingEventSummaryData
{
    public string event_id;
    public string name;
    public string description;
    public string[] skill_ids = Array.Empty<string>();
}

[Serializable]
public class TrainingEventCatalogResponse
{
    public bool success;
    public TrainingEventSummaryData[] events = Array.Empty<TrainingEventSummaryData>();
}

[Serializable]
public class SkillPurchaseRequestData
{
    public string[] skill_ids = Array.Empty<string>();
}

/// <summary>
/// Baseline PvE formulas derived from traits.
/// </summary>
public static class TraitMath
{
    /// <summary>Applies a growth bonus (percent) to a raw training gain.</summary>
    public static int ApplyGrowth(int gain, int growthPercent) =>
        Mathf.Max(0, Mathf.RoundToInt(gain * (1f + growthPercent / 100f)));

    public static float Damage(Traits t) => t.power;
    public static float AttacksPerSecond(Traits t) => 0.5f + t.agility / 200f;
    public static int MaxHealth(Traits t) => 100 + t.defense * 2;
    public static float Armor(Traits t) => t.defense / 2f;
    public static float Penetration(Traits t) => t.impact / 2f;
    public static float SkillTriggerChance(Traits t) => Mathf.Clamp01(t.finesse / 1000f);
    public static float DodgeChance(Traits t) => Mathf.Clamp(t.finesse / 2000f, 0f, 0.5f);

    /// <summary>Damage reduction from armor left after penetration (armor / (armor + 100)).</summary>
    public static float DamageReduction(float armor, float penetration)
    {
        float effective = Mathf.Max(0f, armor - penetration);
        return effective / (effective + 100f);
    }
}

[Serializable]
public class CharacterData
{
    public string id;
    public string name;
    public string title;
    public string color;
    public int tier; // 1 to 5 stars (pulled at 1 to 3, upgradeable to 5)
    public int skill_points = 0;
    public CharacterCatalogData data;
    public Traits traits = new Traits();
    public Traits growth = new Traits();
    public PositionAffinity affinity = new PositionAffinity();
    public GearData gear;
    public string[] skills = Array.Empty<string>();

    public string StarsDisplay => FormatStars(tier);

    public static string FormatStars(int tier)
    {
        int count = Mathf.Max(tier, 1);
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < count; i++)
        {
            sb.Append("<sprite name=\"Star\">");
        }
        return sb.ToString();
    }
}

[Serializable]
public class CharacterCatalogData
{
    public Traits base_traits;
    public Traits growth;
    public string main_trait;
    public PositionAffinity affinity;
    public GearData gear;
    public string[] purchasable_skills = Array.Empty<string>();
    public string[] events = Array.Empty<string>();
}

[Serializable]
public class FinishedTraineeData
{
    public string trainee_id;
    public string completed_at;
    public CharacterData trainee;
    public int score;
    public bool has_score;
}

[Serializable]
public class FinishedTraineesResponse
{
    public bool success;
    public FinishedTraineeData[] trainees;
}

[Serializable]
public class BattleTeamSlotData
{
    public string trainee_id;
    public string lane;
    public int slot;
}

[Serializable]
public class BattleTeamData
{
    public string team_id;
    public BattleTeamSlotData[] slots;
}

[Serializable]
public class BattleAffinityModifierData
{
    public string grade;
    public int percent;
}

[Serializable]
public class BattleTeamsResponse
{
    public bool success;
    public BattleTeamData[] teams;
    public BattleAffinityModifierData[] affinity_modifiers;
}

[Serializable]
public class BattleTeamResponse
{
    public bool success;
    public BattleTeamData team;
}

[Serializable]
public class BattleRunStartResponseData
{
    public bool success;
    public string run_id;
    public int next_battle_number;
    public long started_at_epoch_ms;
    public long travel_duration_seconds;
    public long next_battle_available_at_epoch_ms;
    public bool initial_travel_has_carryover;
    public long server_time_epoch_ms;
    public long total_reward_tokens;
    public string[] party_character_ids;
    public PlayerStats stats;
}

[Serializable]
public class BattleRunStatusResponseData
{
    public bool success;
    public bool active;
    public bool run_over;
    public string run_id;
    public string team_id;
    public int next_battle_number;
    public long started_at_epoch_ms;
    public long travel_duration_seconds;
    public long next_battle_available_at_epoch_ms;
    public bool initial_travel_has_carryover;
    public long server_time_epoch_ms;
    public long total_reward_tokens;
    public string[] party_character_ids;
    public PlayerStats stats;
}

[Serializable]
public class BattleRunResponseData
{
    public bool success;
    public string run_id;
    public int battle_number;
    public int reward_tokens;
    public int next_battle_number;
    public bool run_over;
    public long started_at_epoch_ms;
    public long travel_duration_seconds;
    public long next_battle_available_at_epoch_ms;
    public long server_time_epoch_ms;
    public long total_reward_tokens;
    public string[] party_character_ids;
    public BattleRunBattleData battle;
    public PlayerStats stats;
}

[Serializable]
public class BattleRunAbandonResponseData
{
    public bool success;
    public string message;
}

[Serializable]
public class BattleRunFastTravelResponseData
{
    public bool success;
    public string run_id;
    public int next_battle_number;
    public long next_battle_available_at_epoch_ms;
    public long server_time_epoch_ms;
    public PlayerStats stats;
}

[Serializable]
public class BattleRunBattleData
{
    public bool success;
    public string winner;
}

[Serializable]
public class SupportCardData
{
    public string id;
    public string characterId;
    public string character_id; // as serialized in training runs
    public string character_name;
    public string title;
    public int tier; // 1 (C), 2 (R), 3 (SR)
    public string facility; // "power" | "agility" | "impact" | "defense" | "finesse"
    public int facility_boost = 1;
    public int skill_point_bonus = 0;
    public int level = 1;
    public int copy_level = 1;
    public int multiples;
    public int bond = 20; // 0 to 100%
    public string[] skills = Array.Empty<string>();
    public string[] events = Array.Empty<string>();
    public SupportCardStatData data;

    public string CharacterId => !string.IsNullOrWhiteSpace(character_id) ? character_id : characterId;
    public string CharacterName => !string.IsNullOrWhiteSpace(character_name) ? character_name : CharacterId;
    public int MaxLevel => 20 + Tiers.Clamp(tier) * 10; // 30 / 40 / 50
    public bool IsRainbowEligible => bond >= 80;
    public string CopyLevelDisplay => FormatCopyLevel(copy_level);

    public static string FormatCopyLevel(int copyLevel)
    {
        if (copyLevel < 1 || copyLevel > 5)
        {
            return string.Empty;
        }

        return new string('\u25CF', copyLevel) + new string('\u25CB', 5 - copyLevel);
    }
}

[Serializable]
public class SupportCardStatData
{
    public string facility;
    public int facility_boost = 1;
    public int[] skill_point_bonus = Array.Empty<int>();
    public int[] facility_priority = Array.Empty<int>();
    public int[] rainbow_bonus = Array.Empty<int>();
    public int[] training_bonus = Array.Empty<int>();
    public int[] recovery_bonus = Array.Empty<int>();
    public string[] skills = Array.Empty<string>();
    public string[] events = Array.Empty<string>();
}

[Serializable]
public class FacilityPreview
{
    public string facility;
    public int level;
    public float failure_rate;
    public int energy_cost;
    public int energy_restore;
    public string main_stat;
    public int main_gain;
    public string secondary_stat;
    public int secondary_gain;
    public int skill_points_gain;
    public bool rainbow_active;
    public int rainbow_bonus_percent;
    public string[] present_card_ids = Array.Empty<string>();
}

[Serializable]
public class FacilityLevelMap
{
    public int power = 1;
    public int agility = 1;
    public int impact = 1;
    public int defense = 1;
    public int finesse = 1;

    public int GetLevel(string facility) => facility?.ToLowerInvariant() switch
    {
        "power" => power,
        "agility" => agility,
        "impact" => impact,
        "defense" => defense,
        "finesse" => finesse,
        _ => 1
    };
}

[Serializable]
public class FacilityPreviewMap
{
    public FacilityPreview power;
    public FacilityPreview agility;
    public FacilityPreview impact;
    public FacilityPreview defense;
    public FacilityPreview finesse;

    public FacilityPreview GetPreview(string facility) => facility?.ToLowerInvariant() switch
    {
        "power" => power,
        "agility" => agility,
        "impact" => impact,
        "defense" => defense,
        "finesse" => finesse,
        _ => null
    };
}

[Serializable]
public class TrainingActionResult
{
    public string action;
    public string facility;
    public bool success;
    public float failure_rate;
    public string main_stat;
    public int main_gain;
    public string secondary_stat;
    public int secondary_gain;
    public int skill_points_gain;
    public int energy_consumed;
    public int energy_recovered;
    public int energy_after;
    public bool rainbow_triggered;
}

[Serializable]
public class TrainingRunData
{
    public string run_id;
    public string player_id;
    public string status; // "active" | "completed"
    public int round = 1;
    public int max_rounds = 36;
    public int energy = 100;
    public int max_energy = 100;
    public int skill_points = 0;
    public CharacterData trainee;
    public FacilityLevelMap facility_levels = new FacilityLevelMap();
    public SupportCardData[] support_cards = Array.Empty<SupportCardData>();
    public FacilityPreviewMap facility_previews = new FacilityPreviewMap();
    public TrainingActionResult last_action_result;
    public string event_id;

    public bool IsCompleted => status == "completed" || round > max_rounds;
    public bool HasPendingEvent => !string.IsNullOrEmpty(event_id);
}

[Serializable]
public class EventChoiceData
{
    public string id;
    public string text;
}

[Serializable]
public class EventEffectData
{
    public string type;
    public string trait;
    public int amount;
    public string skill_id;
    public string skill_name;
    public string decision;
}

[Serializable]
public class EventAnimationData
{
    public int before_line;
    public string actor;
    public string animation;
}

[Serializable]
public class TrainingEventData
{
    public string event_id;
    public string name;
    public string[] text = Array.Empty<string>();
    public EventChoiceData[] choices = Array.Empty<EventChoiceData>();
    public EventAnimationData[] animations = Array.Empty<EventAnimationData>();
    public string[] selected_decisions = Array.Empty<string>();
    public int page;
    public int total_pages;
    public int pages_remaining;
    public int chain_progress;
    public int chain_length;
    public EventEffectData[] effects = Array.Empty<EventEffectData>();
}

[Serializable]
public class TrainingEventResponse
{
    public bool success;
    public bool finished;
    public TrainingEventData @event;
    public TrainingRunData run;
}

[Serializable]
public class EventAdvanceRequestData
{
    public string choice_id;
}

[Serializable]
public class TrainingResponse
{
    public bool success;
    public TrainingRunData run;
    public TrainingActionResult action_result;
    public string[] training_texts;
}

[Serializable]
public class GachaRewardData
{
    public string facility;
    public int facility_boost = 1;
    public int[] skill_point_bonus = Array.Empty<int>();
    public int[] facility_priority = Array.Empty<int>();
    public int[] rainbow_bonus = Array.Empty<int>();
    public int[] training_bonus = Array.Empty<int>();
    public int[] recovery_bonus = Array.Empty<int>();
    public Traits base_traits;
    public Traits growth;
    public string main_trait;
    public PositionAffinity affinity;
    public GearData gear;
    public string[] skills;
    public string[] purchasable_skills = Array.Empty<string>();
    public string[] events = Array.Empty<string>();
}

[Serializable]
public class GachaReward
{
    public string id;
    public string characterId;
    public string character_id;
    public string character_name;
    public string name;
    public string title;
    public string color;
    public int tier;
    public string facility;
    public string type; // "character" or "support_card"
    public string awarded_at;
    public GachaRewardData data;

    public int Tier => Tiers.Clamp(tier);

    public bool IsSupportCard => id.StartsWith("sc_");

    public CharacterData ToCharacter() => new CharacterData
    {
        id = id,
        name = name,
        title = title,
        color = color,
        tier = Tier,
        traits = data?.base_traits ?? new Traits(),
        growth = data?.growth ?? new Traits(),
        affinity = data?.affinity ?? new PositionAffinity(),
        gear = data?.gear,
        skills = data?.skills ?? Array.Empty<string>()
    };

    public SupportCardData ToSupportCard() => new SupportCardData
    {
        id = id,
        characterId = !string.IsNullOrWhiteSpace(character_id) ? character_id : characterId,
        character_name = character_name,
        title = title,
        tier = Tier,
        facility = !string.IsNullOrEmpty(facility) ? facility : (data?.facility ?? "power"),
        facility_boost = this.data?.facility_boost ?? 1,
        data = this.data == null ? null : new SupportCardStatData
        {
            facility = this.data.facility,
            facility_boost = this.data.facility_boost,
            skill_point_bonus = this.data.skill_point_bonus,
            facility_priority = this.data.facility_priority,
            rainbow_bonus = this.data.rainbow_bonus,
            training_bonus = this.data.training_bonus,
            recovery_bonus = this.data.recovery_bonus,
            skills = this.data.skills ?? Array.Empty<string>(),
            events = this.data.events ?? Array.Empty<string>()
        },
        skills = data?.skills ?? Array.Empty<string>(),
        events = data?.events ?? Array.Empty<string>()
    };

    public string Label
    {
        get
        {
            string displayName = string.IsNullOrEmpty(name) ? "Unknown" : name;

            if (IsSupportCard)
            {
                SupportCardData card = ToSupportCard();
                string cardTitle = string.IsNullOrEmpty(title) ? "Unknown" : title;
                string header = $"{cardTitle} [{Tiers.ShortName(Tier)} | {card.facility.ToUpperInvariant()}]";
                return card.skills.Length > 0 ? $"{header} ({string.Join(", ", card.skills)})" : header;
            }

            CharacterData character = ToCharacter();
            string text = $"{displayName} [{character.StarsDisplay}]";
            return character.traits.Total > 0 ? $"{text}\n{character.traits}\n{character.affinity}" : text;
        }
    }
}

[Serializable]
public class DailyFeaturedGacha
{
    public string featured_id;
    public string character_id;
    public string character_color;
    public string name;
    public string title;
    public string main_trait;
    public string facility;
    public string rotation_date;
    public string ends_at;
}

[Serializable]
public class DailyGachaBannersResponse
{
    public bool success;
    public DailyFeaturedGacha character;
    public DailyFeaturedGacha support_card;
}

[Serializable]
public class CharacterCatalogResponse
{
    public CharacterData[] characters;
}

[Serializable]
public class GachaResponse
{
    public bool success;
    public string player_id;
    public string target;
    public int pack_cost;
    public GachaReward[] rewards;
    public PlayerStats stats;
}

[Serializable]
public class SupportCardsResponse
{
    public bool success;
    public string player_id;
    public SupportCardData[] support_cards;
}

[Serializable]
public class PlayerCharactersResponse
{
    public bool success;
    public string player_id;
    public OwnedCharacterData[] characters;
}

[Serializable]
public class PlayerCharacterResponse
{
    public bool success;
    public string player_id;
    public OwnedCharacterData character;
}

[Serializable]
public class PlayerSupportCardUpgradeResponse
{
    public bool success;
    public string player_id;
    public SupportCardData support_card;
}

[Serializable]
public class PlayerSupportCardShredResponse
{
    public bool success;
    public string player_id;
    public int tier1_dust_added;
    public int tier2_dust_added;
    public int tier3_dust_added;
    public SupportCardData[] support_cards;
    public PlayerStats stats;
}

[Serializable]
public class PlayerCharacterShredResponse
{
    public bool success;
    public string player_id;
    public int character_shards_added;
    public OwnedCharacterData[] characters;
    public PlayerStats stats;
}

[Serializable]
public class OwnedCharacterData
{
    public string character_id;
    public CharacterData character;
    public int tier;
    public int shards;
}

[Serializable]
public class SupportCardPresetResponse
{
    public bool success;
    public string player_id;
    public string preset_id;
    public string name;
    public string[] support_card_ids;
    public string character_id;
}

[Serializable]
public class SupportCardPresetUpdateRequest
{
    public string preset_id = "default";
    public string name = "Default";
    public string[] support_card_ids;
    public string character_id;
}
