using System.Collections.Generic;
using System.Text;

// Small helpers to turn stat changes into colored text ("Money -80   Energy +4").
public static class EffectText
{
    public static string Format(Effect e, string gainColor, string lossColor)
    {
        if (e == null) return "";
        var sb = new StringBuilder();
        Append(sb, "Money", e.money, gainColor, lossColor);
        Append(sb, "Energy", e.energy, gainColor, lossColor);
        Append(sb, "Grade", e.grade, gainColor, lossColor);
        Append(sb, "Mood", e.mood, gainColor, lossColor);
        return sb.ToString();
    }

    static void Append(StringBuilder sb, string name, int value, string gainColor, string lossColor)
    {
        if (value == 0) return;
        if (sb.Length > 0) sb.Append("   ");
        string color = value > 0 ? gainColor : lossColor;
        string sign = value > 0 ? "+" : "";
        sb.Append("<color=").Append(color).Append(">")
          .Append(name).Append(" ").Append(sign).Append(value)
          .Append("</color>");
    }

    public static Effect Sum(IEnumerable<Effect> list)
    {
        var t = new Effect();
        foreach (var e in list)
        {
            if (e == null) continue;
            t.money += e.money;
            t.energy += e.energy;
            t.grade += e.grade;
            t.mood += e.mood;
        }
        return t;
    }
}
