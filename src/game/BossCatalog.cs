using System;
using System.Collections.Generic;
using Sno = Turbo.Plugins.ActorSnoEnum;

namespace SuperD3Hud.Game
{
    /// <summary>Only combat actors. A boss's pets, UI copies, spells and scenery often share its name.</summary>
    internal static class BossCatalog
    {
        private static readonly Dictionary<Sno, string> Names = new Dictionary<Sno, string>
        {
            { Sno._skeletonking, "Король-скелет" }, { Sno._spiderqueen, "Аранея" },
            { Sno._butcher, "Мясник" }, { Sno._maghda, "Магда" },
            { Sno._zoltunkulle, "Золтун Кулл" }, { Sno._belial, "Белиал" },
            { Sno._belial_trueform, "Белиал" }, { Sno._gluttony, "Кхом" },
            { Sno._siegebreakerdemon, "Штурмовой зверь" }, { Sno._mistressofpain, "Цидея" },
            { Sno._azmodan, "Азмодан" }, { Sno._despair, "Раканот" },
            { Sno._bigred_izual, "Изуал" }, { Sno._diablo, "Диабло" },
            { Sno._terrordiablo, "Диабло" }, { Sno._x1_urzael_boss, "Урзаэль" },
            { Sno._x1_adria_boss, "Адрия" }, { Sno._x1_malthael_boss, "Малтаэль" },
            { Sno._p1_greed, "Алчность" }, { Sno._p6_shepherd_boss, "Босс храма" },
            { Sno._px_totallynowacowlevel_boss, "Коровий босс" },
            { Sno._uber_maghda, "Магда" }, { Sno._uber_siegebreakerdemon, "Штурмовой зверь" },
            { Sno._uber_zoltunkulle, "Золтун Кулл" }, { Sno._uber_gluttony, "Кхом" },
            { Sno._uber_skeletonkingred, "Король-скелет" }, { Sno._uber_despair, "Раканот" },
            { Sno._uber_terrordiablo, "Диабло" }, { Sno._uber_gluttony_diablo, "Кхом" },
            { Sno._uber_zoltunkulle_diablo, "Золтун Кулл" }, { Sno._uber_despair_diablo, "Раканот" },
            { Sno._uber_maghda_diablo, "Магда" }, { Sno._uber_siegebreakerdemon_diablo, "Штурмовой зверь" },
            { Sno._uber_skeletonkingred_diablo, "Король-скелет" },
            { Sno._p43_d1_boss_butcher, "Мясник" }, { Sno._p43_d1_boss_skeletonking, "Король-скелет" },
            { Sno._p43_d1_boss_zoltunkulle, "Лазарь" }, { Sno._p43_d1_boss_diablo, "Диабло" },
            { Sno._x1_speedkill_skeletonking, "Король-скелет" }, { Sno._x1_speedkill_maghda, "Магда" },
            { Sno._x1_speedkill_gluttony, "Кхом" }, { Sno._x1_speedkill_despair, "Раканот" },
            { Sno._x1_speedkill_adria_boss, "Адрия" }
        };

        // The seasonal variants use the same models outside regular rifts.
        private static readonly HashSet<Sno> Guardians = new HashSet<Sno>
        {
            Sno._x1_lr_boss_skeletonking, Sno._x1_lr_boss_gluttony, Sno._x1_lr_boss_despair,
            Sno._x1_lr_boss_malletdemon, Sno._x1_lr_boss_morluspellcaster_ice, Sno._x1_lr_boss_sandmonster,
            Sno._x1_lr_boss_morluspellcaster_fire, Sno._x1_lr_boss_deathmaiden, Sno._x1_lr_boss_secret_cow,
            Sno._x1_lr_boss_squigglet, Sno._x1_lr_boss_sniperangel, Sno._x1_lr_boss_westmarchbrute,
            Sno._x1_lr_boss_dark_angel, Sno._x1_lr_boss_bigred_izual, Sno._x1_lr_boss_demonflyermega,
            Sno._x1_lr_boss_butcher, Sno._x1_lr_boss_zoltunkulle, Sno._x1_lr_boss_mistressofpain,
            Sno._x1_lr_boss_angel_corrupt_a, Sno._x1_lr_boss_creepmob_a, Sno._x1_lr_boss_skeletonsummoner_c,
            Sno._x1_lr_boss_succubus_a, Sno._x1_lr_boss_snakeman_melee_belial, Sno._x1_lr_boss_terrordemon_a,
            Sno._x1_lr_boss_ratking_a, Sno._x1_lr_boss_shepherd
        };

        private static readonly HashSet<Sno> Seasonal = new HashSet<Sno>
        {
            Sno._p73_lr_boss_gluttony, Sno._p73_lr_boss_bigred_izual, Sno._p73_lr_boss_butcher,
            Sno._p73_lr_boss_despair, Sno._p73_lr_boss_malletdemon, Sno._p73_lr_boss_mistressofpain,
            Sno._p73_lr_boss_sandmonster, Sno._p73_lr_boss_squigglet, Sno._p73_lr_boss_succubus_a,
            Sno._p73_lr_boss_terrordemon_a, Sno._p73_lr_boss_westmarchbrute,
            Sno._p76_lr_boss_gluttony, Sno._p76_lr_boss_bigred_izual, Sno._p76_lr_boss_butcher,
            Sno._p76_lr_boss_despair, Sno._p76_lr_boss_malletdemon, Sno._p76_lr_boss_mistressofpain,
            Sno._p76_lr_boss_sandmonster, Sno._p76_lr_boss_squigglet, Sno._p76_lr_boss_succubus_a,
            Sno._p76_lr_boss_terrordemon_a, Sno._p76_lr_boss_westmarchbrute
        };

        private static readonly HashSet<Sno> Copies = new HashSet<Sno>
        {
            Sno._x1_lr_boss_minion_swarm_a, Sno._x1_lr_boss_minion_electriceel_b,
            Sno._x1_lr_boss_minion_shadowvermin_a, Sno._x1_lr_boss_minion_terrordemon_clone_c,
            Sno._x1_lr_boss_malletdemon_fallingrocks, Sno._x1_lr_boss_firenova_projectile,
            Sno._x1_lr_boss_symbol, Sno._x1_lr_boss_ratking_ratvolcano_a, Sno._x1_lr_boss_ratking_a_ui,
            Sno._x1_lr_boss_terrordemon_a_breathminion, Sno._x1_lr_boss_terrordemon_a_projectile,
            Sno._p4_lr_boss_sandmonster_turret, Sno._cos_pet_diablo, Sno._cos_pet_butcher,
            Sno._p7_cos_pet_azmodan_a, Sno._uber_berserker_maghdapet, Sno._uber_gluttony_slime,
            Sno._uber_soulripper_despair, Sno._p6_shepherd_boss_echo,
            Sno._x1_adria_boss_scriptedsequenceonly, Sno._x1_malthael_boss_background,
            Sno._x1_malthael_boss_entrance_copies, Sno._x1_malthael_boss_bssattractor,
            Sno._uber_shield_skeleton_red, Sno._uber_skeleton_twohander_red, Sno._uber_skeletonarcher_red,
            Sno._x1_cesspool_slime_minion_lr_boss, Sno._x1_zombie_male_skeleton_a_lr_boss,
            Sno._x1_zombiefemale_skeleton_a_lr_boss, Sno._x1_zombieskinny_skeleton_a_lr_boss,
            Sno._x1_westmarchhound_skeleton_a_lr_boss
        };

        internal static MonsterMarker MakeMarker(ActorRecord record, int world, uint? team,
            float? hp, float? maximum, ActorSnapshot previous)
        {
            if (!record.IsMonster || record.Deleted || world == 0 || world == -1 ||
                record.WorldId != world || record.Sno <= 0 || record.Id == -1 ||
                !(Math.Abs(record.X) <= 1000000f && Math.Abs(record.Y) <= 1000000f) ||
                !hp.HasValue || !(hp.Value >= 1f) || float.IsInfinity(hp.Value) ||
                (team.HasValue && team.Value != 10u)) return null;

            Sno sno = (Sno)record.Sno;
            bool guardian = Guardians.Contains(sno);
            string name;
            bool named = Names.TryGetValue(sno, out name);
            bool seasonal = Seasonal.Contains(sno);
            bool flagged = record.Rarity == (int)MonsterRarity.Boss;
            if (flagged && Copies.Contains(sno)) return null;
            // Some scripted actors have 1 HP and no team. Require a second
            // signal before treating an unflagged actor like that as a boss.
            if (!team.HasValue && !record.IsElite && hp.Value < 10f) return null;
            bool boss = flagged || named || guardian || seasonal;
            float max = maximum.HasValue && !float.IsInfinity(maximum.Value) && maximum.Value >= hp.Value
                ? maximum.Value : 0f;
            bool knownMax = max > 0;
            if (boss && !knownMax && previous != null && previous.WorldId == world)
            {
                foreach (MonsterMarker last in previous.Monsters)
                {
                    if (!last.IsBoss) break; // sorted first, even in a crowded rift
                    if (last.Id != record.Id || last.Sno != record.Sno) continue;
                    max = last.MaxHealth;
                    knownMax = last.MaxHealthKnown && max >= hp.Value;
                    break;
                }
            }
            return new MonsterMarker
            {
                Id = record.Id, Sno = record.Sno, Rarity = record.Rarity,
                X = record.X, Y = record.Y, Health = hp.Value, MaxHealth = Math.Max(hp.Value, max),
                MaxHealthKnown = knownMax, IsBoss = boss, IsGuardian = guardian,
                IsElite = boss || record.IsElite,
                Label = guardian ? "Страж портала" : named ? name : boss ? "Босс" : record.IsElite ? "Элита" : ""
            };
        }
    }
}
