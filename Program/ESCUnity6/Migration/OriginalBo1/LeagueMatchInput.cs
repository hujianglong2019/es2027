using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using JsonObject = System.Collections.Generic.Dictionary<string, object>;

internal sealed class LeagueMatchInput
{
    public string date;
    public int seed;
    public int bestOf;
    public bool isFriendly;
    public LeagueSideInput[] sides;

    private static LeagueMatchInput Parse(JsonObject root)
    {
        return new LeagueMatchInput
        {
            date = (string)root["date"],
            seed = ReadInt(root, "seed"),
            bestOf = ReadInt(root, "bestOf"),
            isFriendly = (bool)root["isFriendly"],
            sides = ReadArray(root, "sides", item =>
            {
                var side = (JsonObject)item;
                return new LeagueSideInput
                {
                    side = ReadInt(side, "side"),
                    teamTemplateId = ReadInt(side, "teamTemplateId"),
                    teamInstructions = ReadArray(side, "teamInstructions", value => Convert.ToInt32(value)),
                    starters = ReadArray(side, "starters", value => ParseStarter((JsonObject)value))
                };
            })
        };
    }

    private static LeagueStarterInput ParseStarter(JsonObject starter)
    {
        return new LeagueStarterInput
        {
            memberId = ReadInt(starter, "memberId"),
            memberTemplateId = ReadInt(starter, "memberTemplateId"),
            position = ReadInt(starter, "position"),
            heroId = ReadInt(starter, "heroId"),
            selectedSkillIndex = ReadInt(starter, "selectedSkillIndex"),
            selectedSkillEffectId = ReadInt(starter, "selectedSkillEffectId"),
            activeSkillEffectId = ReadInt(starter, "activeSkillEffectId"),
            heroMastery = ReadInt(starter, "heroMastery"),
            rawHeroMastery = ReadInt(starter, "rawHeroMastery"),
            endurance = ReadInt(starter, "endurance"),
            name = (string)starter["name"],
            primaryPosition = (string)starter["primaryPosition"],
            rawAbilities = ReadArray(starter, "rawAbilities", value => Convert.ToSingle(value)),
            matchAbilities = ReadArray(starter, "matchAbilities", value => Convert.ToSingle(value)),
            recallHealthFraction = Convert.ToSingle(starter["recallHealthFraction"]),
            skills = ReadArray(starter, "skills", item =>
            {
                var skill = (JsonObject)item;
                return new LeagueSkillInput
                {
                    index = ReadInt(skill, "index"),
                    stars = ReadInt(skill, "stars"),
                    effectId = ReadInt(skill, "effectId"),
                    heroId = ReadInt(skill, "heroId"),
                    type = (string)skill["type"],
                    character = (string)skill["character"]
                };
            })
        };
    }

    private static int ReadInt(JsonObject data, string key)
    {
        return Convert.ToInt32(data[key], CultureInfo.InvariantCulture);
    }

    private static T[] ReadArray<T>(JsonObject data, string key, Converter<object, T> convert)
    {
        return ((List<object>)data[key]).ConvertAll(convert).ToArray();
    }

    public static LeagueMatchInput Load(string path, int seed, EMGame game)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        var input = Parse((JsonObject)MiniJSON.Json.Deserialize(File.ReadAllText(path)));
        if (input.isFriendly || input.bestOf != 1 || input.seed != seed ||
            input.sides == null || input.sides.Length != 2)
        {
            throw new InvalidDataException("Expected an exported league BO1 with seed " + seed);
        }

        DateTime date = DateTime.ParseExact(input.date, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        typeof(EMGame).GetProperty("CurrentDate").GetSetMethod(true).Invoke(game, new object[] { date });
        for (int side = 0; side < input.sides.Length; side++)
        {
            var team = input.sides[side];
            if (team == null || team.side != side || team.teamInstructions == null ||
                team.teamInstructions.Length != 5 || team.starters == null || team.starters.Length != 5)
            {
                throw new InvalidDataException("Invalid exported lineup for side " + side);
            }

            for (int position = 0; position < team.starters.Length; position++)
            {
                var member = team.starters[position];
                if (member == null || member.position != position || member.rawAbilities == null ||
                    member.matchAbilities == null || member.rawAbilities.Length != 5 || member.matchAbilities.Length != 5)
                {
                    throw new InvalidDataException("Invalid starter for side " + side + ", position " + position);
                }
            }
        }

        return input;
    }

    public void ValidateApplied(MobaCoreGame core, string output)
    {
        var report = new StringBuilder("side,position,hero,activeSkill,mastery,recallHealth,spirit,spiritLimit,stress,stressLimit\n");
        for (int side = 0; side < sides.Length; side++)
        {
            for (int position = 0; position < sides[side].starters.Length; position++)
            {
                var expected = sides[side].starters[position];
                var actual = core._teams[side]._players[position];
                var champion = actual._mobaPlayerChampion;
                if (champion._champion.id != expected.heroId || champion._skillID != expected.activeSkillEffectId ||
                    champion._skillStarLevel != expected.heroMastery ||
                    Math.Abs(actual.backBaseHpPercent - expected.recallHealthFraction) > 0.0001f)
                {
                    throw new InvalidDataException("Applied draft or recall behavior differs for side " + side + ", position " + position + ": hero=" + champion._champion.id + ", skill=" + champion._skillID + ", mastery=" + champion._skillStarLevel + ", recall=" + actual.backBaseHpPercent);
                }

                for (int ability = 0; ability < expected.matchAbilities.Length; ability++)
                {
                    if (Math.Abs(actual.GetPlayerAttribute((EMGameAblilityMoba)(ability + 1)) - expected.matchAbilities[ability]) > 0.0001f)
                        throw new InvalidDataException("Applied ability differs for side " + side + ", position " + position + ", ability " + ability + ": got " + actual.GetPlayerAttribute((EMGameAblilityMoba)(ability + 1)) + ", expected " + expected.matchAbilities[ability]);
                }

                report.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5:R},{6:R},{7:R},{8:R},{9:R}\n",
                    side, (MobaPlayerPosition)position, champion._champion.id, champion._skillID,
                    champion._skillStarLevel, actual.backBaseHpPercent,
                    actual._spirit, actual._spiritLimit, actual._stress, actual._stressLimit);
            }
        }

        File.WriteAllText(Path.Combine(output, "applied-league-input.csv"), report.ToString());
    }
}

internal sealed class LeagueSideInput
{
    public int side;
    public int teamTemplateId;
    public int[] teamInstructions;
    public LeagueStarterInput[] starters;
}

internal sealed class LeagueStarterInput
{
    public int memberId;
    public int memberTemplateId;
    public int position;
    public int heroId;
    public int selectedSkillIndex;
    public int selectedSkillEffectId;
    public int activeSkillEffectId;
    public int heroMastery;
    public int rawHeroMastery;
    public int endurance;
    public string name;
    public string primaryPosition;
    public float[] rawAbilities;
    public float[] matchAbilities;
    public float recallHealthFraction;
    public LeagueSkillInput[] skills;

    public void Apply(EMTeamMember member)
    {
        member._data.id = memberId;
        member._data.nickName = name;
        member._data.position = new[] { primaryPosition };
        member._data.abilityNew = rawAbilities;
        member._data.endurance = endurance;
        member.ResetEndurance();
        member.skills.Clear();
        foreach (var skill in skills)
        {
            var original = new EMTeamMember.MemberSkill(
                (EMMobaSkillType)Enum.Parse(typeof(EMMobaSkillType), skill.type),
                skill.stars, skill.effectId, skill.heroId, (EMCharacter)Enum.Parse(typeof(EMCharacter), skill.character));
            original.index = skill.index;
            member.skills.Add(original);
        }

        member.mobaGameUseHero = heroId;
        member.mobaGameUseHeroSkillIndex = selectedSkillIndex;
        var selected = selectedSkillIndex == 0 ? null : member.GetSkill(selectedSkillIndex);
        int effect = selected == null ? 0 : selected.skill;
        if (effect != selectedSkillEffectId || member.GetHeroSkillLevel(heroId) != rawHeroMastery)
            throw new InvalidDataException("Original skill mapping differs for player " + memberId);

        member.mobaGameUseHeroSkill = effect;
    }
}

internal sealed class LeagueSkillInput
{
    public int index;
    public int stars;
    public int effectId;
    public int heroId;
    public string type;
    public string character;
}
