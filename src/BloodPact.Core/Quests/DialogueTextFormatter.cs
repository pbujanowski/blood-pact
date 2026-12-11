using System.Text;
using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.Quests;

/// <summary>
/// Resolves gender-aware dialogue tokens. The formatter reuses an internal
/// <see cref="StringBuilder"/> and caches the last result so steady-state dialogue
/// rendering does not allocate new strings every frame.
/// </summary>
public sealed class DialogueTextFormatter
{
    private readonly StringBuilder _builder = new(256);
    private string _cachedTemplate = string.Empty;
    private string _cachedResult = string.Empty;
    private CharacterGender _cachedGender = CharacterGender.Male;
    private bool _hasCache;

    public string Format(string? template, CharacterGender gender)
    {
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        if (_hasCache && _cachedGender == gender && string.Equals(_cachedTemplate, template, StringComparison.Ordinal))
        {
            return _cachedResult;
        }

        _builder.Clear();
        for (var i = 0; i < template.Length; i++)
        {
            var character = template[i];
            if (character == '{' && TryResolveToken(template, i, gender, out var tokenLength, out var replacement))
            {
                _builder.Append(replacement);
                i += tokenLength;
                continue;
            }

            _builder.Append(character);
        }

        _cachedTemplate = template;
        _cachedGender = gender;
        _cachedResult = _builder.ToString();
        _hasCache = true;
        return _cachedResult;
    }

    private static bool TryResolveToken(
        string template,
        int start,
        CharacterGender gender,
        out int length,
        out string replacement)
    {
        length = 0;
        replacement = string.Empty;

        var end = template.IndexOf('}', start + 1);
        if (end < 0)
        {
            return false;
        }

        var token = template.AsSpan(start + 1, end - start - 1);
        var female = gender == CharacterGender.Female;

        if (token.SequenceEqual("Title"))
        {
            replacement = female ? "Lady" : "Lord";
        }
        else if (token.SequenceEqual("title"))
        {
            replacement = female ? "lady" : "lord";
        }
        else if (token.SequenceEqual("Subject"))
        {
            replacement = female ? "she" : "he";
        }
        else if (token.SequenceEqual("Object"))
        {
            replacement = female ? "her" : "him";
        }
        else if (token.SequenceEqual("Possessive"))
        {
            replacement = female ? "her" : "his";
        }
        else
        {
            return false;
        }

        length = end - start;
        return true;
    }
}
