using GdUnit4;
using Godot;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    [RequireGodotRuntime]
    public class LoadoutTest
    {
        private static int Weapon(string name) => System.Array.FindIndex(LoadoutScreen.Catalog, w => w.DisplayName == name);

        [TestCase]
        public void TravelsAsANumber()
        {
            foreach (var loadout in new[] { new Loadout(0, 1), new Loadout(3, 2), new Loadout(2) })
                AssertThat(Loadout.Unpack(loadout.Pack())).IsEqual(loadout);
        }

        [TestCase]
        public void OnlyAMainWeaponWithThePistol()
        {
            WeaponData[] all = LoadoutScreen.Catalog;
            var valid = Enumerable.Range(0, 256).Select(Loadout.Unpack).Where(l => l.IsValid(all)).ToList();
            AssertThat(valid.Count).IsEqual(5); // de todo lo que puede llegar por la red, solo estas
            AssertThat(valid.All(l => l.Second == Loadout.Pistol && l.First != Loadout.Pistol && all[l.First].Selectable)).IsTrue();
            AssertThat(valid.Contains(Loadout.Default)).IsTrue();
            AssertThat(new Loadout(Weapon("Escopeta"), Weapon("Rifle")).IsValid(all)).IsFalse();
            AssertThat(Loadout.WithPistol(Weapon("Lanzacohetes")).IsValid(all)).IsFalse();
        }

        [TestCase]
        public void WhatWasSavedWithTwoWeaponsBecomesTheFirstMain()
        {
            WeaponData[] all = LoadoutScreen.Catalog;
            int shotgun = Weapon("Escopeta"), rifle = Weapon("Rifle");
            Loadout From(int first, int second) => Loadout.FromSaved(new Loadout(first, second).Pack(), all);
            AssertThat(From(0, rifle)).IsEqual(Loadout.WithPistol(rifle));
            AssertThat(From(rifle, 0)).IsEqual(Loadout.WithPistol(rifle));
            AssertThat(From(shotgun, rifle)).IsEqual(Loadout.WithPistol(shotgun));
            // Nada guardado, o algo estropeado, deja algo con lo que se puede jugar.
            foreach (int packed in Enumerable.Range(-5, 300)) AssertThat(Loadout.FromSaved(packed, all).IsValid(all)).IsTrue();
        }

        [TestCase]
        public void EveryWeaponFitsInTheCommand() => AssertThat(LoadoutScreen.Catalog.Length <= 15).IsTrue(); // cuatro bits en PlayerCommand, y en Loadout.Pack el cero es «ninguna»

        [TestCase]
        public void EveryMainSaysWhatItIsGoodAtAndItsWeakness() =>
            AssertThat(LoadoutScreen.Catalog.Where(w => w.Selectable).All(w => w.Description != "" && w.Weakness != "")).IsTrue();

        [TestCase]
        public void CannotUseAWeaponThatIsNotCarried()
        {
            Player player = PlayerRulesTest.Spawn();
            player.NextLoadout = Loadout.WithPistol(Weapon("Escopeta"));
            player.Respawn(Vector2.Zero, 0);
            player.Controller.Simulate(new PlayerCommand { Tick = 1, Weapon = Weapon("Rifle") });
            int cheated = player.Weapons.Index;
            player.Controller.Simulate(new PlayerCommand { Tick = 2, Weapon = Loadout.Pistol });
            int allowed = player.Weapons.Index;
            player.Respawn(Vector2.Zero, 0);
            int reborn = player.Weapons.Index;
            player.Free();
            AssertThat(cheated).IsEqual(Weapon("Escopeta"));
            AssertThat(allowed).IsEqual(Loadout.Pistol);
            AssertThat(reborn).IsEqual(Weapon("Escopeta")); // cada vida empieza con la principal en la mano
        }

        [TestCase]
        public void ChangingWeaponsWaitsForTheNextLife()
        {
            Player player = PlayerRulesTest.Spawn();
            player.NextLoadout = new Loadout(2, 3);
            Loadout before = player.Weapons.Carried;
            player.Respawn(Vector2.Zero, 0);
            Loadout after = player.Weapons.Carried;
            int inHand = player.Weapons.Index;
            player.Free();
            AssertThat(before).IsEqual(Loadout.Default);
            AssertThat(after).IsEqual(new Loadout(2, 3));
            AssertThat(inHand).IsEqual(2);
        }

        [TestCase]
        public void ChoicesThatArriveLateWaitForTheNextLife()
        {
            Player player = PlayerRulesTest.Spawn();
            bool Open(System.Action spend)
            {
                player.Respawn(Vector2.Zero, 0);
                player.AwaitChoices();
                spend();
                return player.CanStillEquip;
            }
            void Play(int ticks, bool fire = false)
            {
                for (int i = 0; i < ticks; i++) player.Controller.Simulate(new PlayerCommand { Tick = 1000 + i, Weapon = player.Weapons.Index, Fire = fire });
            }
            bool entering = Open(() => Play(60)), late = Open(() => Play(120)), fired = Open(() => Play(1, fire: true));
            bool threw = Open(player.LoseProtection), reborn = Open(() => player.Respawn(Vector2.Zero, 0));
            player.Free();
            AssertThat(entering).IsTrue();
            AssertThat(late || fired || threw || reborn).IsFalse();
        }

        /// <summary>Lo de esta lista lo recibe todo el mundo, rivales incluidos. Antes de añadir algo, pensar qué delata: las armas que lleva cada uno dirían de quién es una bala silenciada.</summary>
        [TestCase]
        public void OnlyThisIsToldToEveryone()
        {
            var config = GD.Load<SceneReplicationConfig>("res://scenes/entities/player/player_state_server_to_all.tres");
            AssertThat(string.Join(" ", config.GetProperties().Select(p => p.ToString().Split(':')[^1]).OrderBy(p => p, System.StringComparer.Ordinal)))
                .IsEqual("Badge BleedSeconds Deaths DisplayName Kills Life Perks Points ReviveShare Skin Team Trail Wins");
        }

        [TestCase]
        public void PelletsFillTheWholeConeWithoutLeavingIt()
        {
            Player player = PlayerRulesTest.Spawn();
            player.Weapons.Carried = new Loadout(Weapon("Escopeta"), Weapon("Rifle"));
            WeaponData shotgun = player.Weapons.Current;
            float[] angles = Enumerable.Range(0, shotgun.Pellets).Select(i => Mathf.RadToDeg(player.Weapons.SpreadAngle(new PlayerCommand { Tick = 77 }, 5, i))).ToArray();
            player.Free();
            AssertThat(angles.All(a => Mathf.Abs(a) <= shotgun.SpreadDegrees + 0.01f)).IsTrue();
            AssertThat(angles.SequenceEqual(angles.OrderBy(a => a))).IsTrue();
            AssertThat(angles[^1] - angles[0] > shotgun.SpreadDegrees).IsTrue();
        }
    }
}
