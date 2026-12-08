using System;

namespace DAO.Rules
{
    public enum Area { Geist, Koerper, Seele }
    public enum Side { Helden, Gegner }
    public enum Reach { Kurz, Mittel, Hoch, Fern }
    /// <summary>Waffenarten im Fernkampf, Quelle: fernkampf.md</summary>
    public enum RangedKind { Keine, Wurf, Schleuder, Schuss, Feuer }
    public enum Posture { Stehen, Hocke, Liegen }

    /// <summary>Quelle: spielregeln/kampf_bewegung/schaden_wunden.md</summary>
    public sealed class WoundTrack
    {
        readonly int[] injuries = new int[3];
        readonly int[] exhaustions = new int[3];

        public int Injuries(Area area) => injuries[(int)area];
        public int Exhaustions(Area area) => exhaustions[(int)area];

        public int Total =>
            injuries[0] + injuries[1] + injuries[2] + exhaustions[0] + exhaustions[1] + exhaustions[2];

        public bool Exitus => injuries[0] >= 6 || injuries[1] >= 6 || injuries[2] >= 6;
        public bool Incapacitated => Exitus || Total >= 5;

        /// <summary>Verletzungen überschreiben zuerst vorhandene Erschöpfungen.</summary>
        public void AddInjuries(Area area, int count)
        {
            var i = (int)area;
            exhaustions[i] -= Math.Min(count, exhaustions[i]);
            injuries[i] += count;
        }

        /// <summary>Jede Erschöpfung ab der sechsten auf einem Gebiet wird zur Verletzung.</summary>
        public void AddExhaustions(Area area, int count)
        {
            var i = (int)area;
            for (var n = 0; n < count; n++)
            {
                if (injuries[i] + exhaustions[i] < 5)
                {
                    exhaustions[i]++;
                    continue;
                }
                if (exhaustions[i] > 0) exhaustions[i]--;
                injuries[i]++;
            }
        }
    }

    /// <summary>Werte aus spielwelt/waren_dienste/schilde.md und fernkampf.md</summary>
    public sealed class Weapon
    {
        public string Name;
        public int Delay;              // VZ
        public int DiceCount = 1;
        public int DiceSides = 6;
        public int DamageBonus;
        public int AttackBonus;
        public int? ParryBonus;
        public double AgilityShare = 1.0 / 3;
        public double DexterityShare = 1.0 / 3;
        public double StrengthShare = 1.0 / 3;
        public Reach Reach = Reach.Mittel;

        // Fernkampf
        public RangedKind Kind;
        public int Range;              // fern (n): so viele Meter ohne Nachteil
        public int LoadDelay;          // VZ (Laden)
        public int? DrawTime;          // VZ (Ziehen) aus der Waffentabelle, sonst die halbe VZ
        public bool NoSheath;          // ohne Scheide dauern Ziehen und Wegstecken doppelt

        public bool IsRanged => Kind != RangedKind.Keine;
        public bool NeedsLoading =>
            Kind == RangedKind.Schleuder || Kind == RangedKind.Schuss || Kind == RangedKind.Feuer;
        public int DrawDelay => (DrawTime ?? (Delay + 1) / 2) * (NoSheath ? 2 : 1);
        public int StowDelay => Delay * (NoSheath ? 2 : 1);

        public string DamageText =>
            DamageBonus == 0 ? $"{DiceCount}W{DiceSides}" : $"{DiceCount}W{DiceSides}+{DamageBonus}";

        public int AttributeBase(int agility, int dexterity, int strength) =>
            (int)Math.Round(agility * AgilityShare + dexterity * DexterityShare + strength * StrengthShare,
                MidpointRounding.AwayFromZero);

        public static Weapon Sword() => new Weapon
        {
            Name = "Schwert", Delay = 8, DiceSides = 10, DamageBonus = 2,
            AttackBonus = 4, ParryBonus = 3, Reach = Reach.Mittel
        };

        public static Weapon ShortSword() => new Weapon
        {
            Name = "Kurzschwert", Delay = 7, DiceSides = 8, DamageBonus = 1,
            AttackBonus = 4, ParryBonus = 3, Reach = Reach.Kurz,
            AgilityShare = 0.5, DexterityShare = 0.25, StrengthShare = 0.25
        };

        /// <summary>Waffe aus dem Kreaturenblatt der Wegelagerer.</summary>
        public static Weapon BanditClub() => new Weapon
        {
            Name = "Knüppel", Delay = 9, DiceSides = 8, DamageBonus = 2,
            ParryBonus = 0, Reach = Reach.Mittel
        };

        public static Weapon ShortBow() => new Weapon
        {
            Name = "Kurzbogen", Delay = 8, LoadDelay = 12, DiceSides = 10, AttackBonus = 3,
            Reach = Reach.Fern, Kind = RangedKind.Schuss, Range = 12, NoSheath = true,
            AgilityShare = 0.25, DexterityShare = 0.5, StrengthShare = 0.25
        };

        public static Weapon Sling() => new Weapon
        {
            Name = "Schleuder", Delay = 10, LoadDelay = 6, DiceSides = 8,
            Reach = Reach.Fern, Kind = RangedKind.Schleuder, Range = 12,
            AgilityShare = 0.2, DexterityShare = 0.4, StrengthShare = 0.4
        };

        public static Weapon ThrowingAxe() => new Weapon
        {
            Name = "Wurfbeil", Delay = 8, DrawTime = 4, DiceCount = 2, DiceSides = 4, DamageBonus = 2,
            AttackBonus = 4, Reach = Reach.Fern, Kind = RangedKind.Wurf, Range = 6,
            AgilityShare = 0.25, DexterityShare = 0.25, StrengthShare = 0.5
        };
    }

    public sealed class Combatant
    {
        public string Name;
        public Side Side;
        public Weapon Weapon;               // in der Hand
        public Weapon Reserve;              // zweite Waffe am Gürtel oder auf dem Rücken

        public int Agility = 10, Dexterity = 10, Strength = 10, Constitution = 10, Perception = 10;
        public int Intuition = 10, Will = 10;
        public int WeaponSkill;             // Fertigkeit für die Nahkampfwaffe
        public int RangedSkill;             // Fertigkeit für die Fernkampfwaffe
        public int SleightOfHand;           // Fertigkeit Fingerfertigkeit
        public int Evasion;                 // Fertigkeit Gewandtheit
        public int InitiativeAdvantage;
        public int Protection;
        public int Speed = 4;               // GS in Metern
        public int SizeClass;               // -1, 0, +1

        // Kreaturen geben feste Werte an.
        public int? FixedAttack, FixedParry, FixedDodge, FixedInitiativeTarget, FixedBodyStrength;

        // Laufender Kampf
        public readonly WoundTrack Wounds = new WoundTrack();
        public Cell Position;
        public int Initiative;
        public int PenaltyDice;             // Nachteile für die nächste Probe
        public int FreeDice;                // aus weißen Kampfwürfeln
        public bool Loaded;                 // Schleuder-, Schuss- und Feuerwaffen
        public bool Aimed;                  // Vorteil durch Zielen für den nächsten Schuss
        public bool MayStep;                // freier Schritt nach der Abwehr
        public Cell LastMove;               // Versatz durch die letzte Handlung, (0,0) = stand dabei
        public Posture Posture;

        public bool Able => !Wounds.Incapacitated;
        public bool IsCreature => FixedAttack.HasValue;
        public bool CanDodge => !IsCreature || FixedDodge.HasValue;
        /// <summary>Die Waffe in der Hand kann sofort benutzt werden.</summary>
        public bool Ready => !Weapon.NeedsLoading || Loaded;
        public bool CanParry => Weapon.ParryBonus.HasValue;

        public int BodyStrength => FixedBodyStrength ??
            (int)Math.Round((2 * Constitution + Strength) / 10.0, MidpointRounding.AwayFromZero);

        int AttributeBase => Weapon.AttributeBase(Agility, Dexterity, Strength);
        public int AttackValue => FixedAttack ??
            AttributeBase + (Weapon.IsRanged ? RangedSkill : WeaponSkill) + Weapon.AttackBonus;
        public int ParryValue => FixedParry ?? AttributeBase + WeaponSkill + (Weapon.ParryBonus ?? 0);
        public int DodgeValue => FixedDodge ?? Agility + Evasion;
        /// <summary>Gegen Fernkampf zählt Intuition statt Beweglichkeit.</summary>
        public int RangedDodgeValue => FixedDodge ?? Intuition + Evasion;
        public int HandlingValue => Dexterity + SleightOfHand;   // laden und ziehen
        public int AimValue => Will + RangedSkill;
        public int PostureValue => Agility + Evasion;            // hocken, hinwerfen, aufstehen
    }
}
