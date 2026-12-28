using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Pazaak;
using Casino.Core.Scoundrel;
using UnityEngine;

namespace Lbc.Games
{
    // What guests do at the tables for one player: they play whole games by the real rules. No bets, nothing is booked,
    // and the own dice of the show: the luck of the player is not touched.

    public sealed partial class Pazaak
    {
        private Transform _fanYou, _fanThem;
        protected override bool HandDeals => false;

        /// <summary>The cards of the side deck go into the left hand, faces to their owner.</summary>
        private Transform Gather(Person p, List<CardObj> cards, List<Texture> faces)
        {
            var fan = new GameObject("side deck").transform; fan.SetParent(Root, false); for (int i = 0; i < cards.Count; i++) { var c = cards[i]; float at = i - (cards.Count - 1) / 2f; c.T.SetParent(fan, false); c.T.localScale = Vector3.one * 1.15f; c.T.localPosition = new Vector3(at * .027f, i * -.0012f, -Mathf.Abs(at) * .005f); c.T.localRotation = Quaternion.Euler(0, at * 9, 180); if (faces != null) Kit.Canvas(c.Go, "canvas_front", faces[i], .55f); }
            p.Fan(fan); return fan;
        }
        protected override IEnumerator Show()
        {
            var me = Visitor; var luck = new SeededRng(Random.Range(1, 1 << 30)); yield return Random.Range(.5f, 2f);
            while (true)
            {
                ClearTable(); _settled = false; _game = new PazaakGame(luck, new PazaakDealer(PazaakDifficulty.Normal)); _game.StartMatch(PazaakLibrary.DefaultPlayerDeck()); DealHands(false); Say("card_shuffle");
                _fanYou = Gather(me, _hand.Where(c => c != null).ToList(), null); if (Dealer != null) { var some = PazaakLibrary.DefaultPlayerDeck(); _fanThem = Gather(Dealer, _foe, _foe.Select((c, i) => HandFace(some[(i * 3 + _game.PlayerHand.Count) % some.Count])).ToList()); } Paint(); yield return 1.2f; yield return Reveal();
                while (!_game.IsMatchOver)
                {
                    if (_game.Phase == PazaakPhase.SetOver) { bool won = _game.LastSetResult == PazaakSetResult.PlayerWon, lost = _game.LastSetResult == PazaakSetResult.DealerWon; if (won) me.Feel(Mood.Talk, 2); if (lost) Dealer?.Feel(Mood.Talk, 2); yield return Random.Range(2f, 3.5f); yield return Clearing(); continue; }
                    me.LookAt(_fanYou != null && Random.value < .5f ? _fanYou.position : Root.TransformPoint(At(YouX[1], RowY[1])), 2.5f); Dealer?.LookAt(Random.value < .6f ? me.HeadAt : Root.TransformPoint(At(ThemX[1], RowY[1])), 3); yield return Random.Range(1.4f, 3.6f);
                    int total = _game.Player.Total, h = -1; bool plus = true; if (_game.CanPlayHandCard) for (int i = 0; i < _game.PlayerHand.Count; i++) { var c = _game.PlayerHand[i]; if (c.Kind != PazaakKind.Plus && c.Kind != PazaakKind.Minus && c.Kind != PazaakKind.Dual) continue; foreach (bool up in new[] { true, false }) { if (c.Kind == PazaakKind.Plus && !up || c.Kind == PazaakKind.Minus && up) continue; int to = total + (up ? 1 : -1) * Mathf.Abs(c.Value); if (to == 20 || total > 20 && to <= 20 && to > 14 || total < 17 && to == 19) { h = i; plus = up; } } }
                    if (h >= 0)
                    {   // the other hand takes the card out of the fan and brings it to the table
                        var card = _hand[_places[h]]; me.LookAt(_fanYou.position, 2); me.Reach(false, card.T.position, .5f, Grip.Loose, .03f); me.Wait(false, .2f, Grip.Pinch); yield return .7f; Use2(h, plus); yield return Reveal(); yield return .6f; continue;
                    }
                    if (total >= 17 && total <= 20) { me.Gesture(1); yield return .5f; _game.Stand(); } else { me.Tap(1); yield return .45f; _game.EndTurn(); } Say("blip"); yield return Reveal();
                }
                (_game.PlayerWonMatch ? me : Dealer)?.Feel(Random.value < .4f ? Mood.Cheer : Mood.Talk, 2.5f); (_game.PlayerWonMatch ? Dealer : me)?.Feel(Mood.Slump, 2.5f); yield return Random.Range(4f, 8f); me.Fan(null); Dealer?.Fan(null);
            }
        }
        private void Use2(int h, bool positive) { int place = _places[h]; Drop(_flying); _flying = _hand[place]; _hand[place] = null; _places.RemoveAt(h); _game.PlayHandCard(h, positive, 0); }
        protected override void EndShow() { ClearTable(); foreach (var f in new[] { _fanYou, _fanThem }) if (f != null) Object.Destroy(f.gameObject); _fanYou = _fanThem = null; _settled = false; _game = new PazaakGame(Rng); Paint(); }
    }

    public sealed partial class Scoundrel
    {
        /// <summary>A guest goes through the dungeon: lays out the rooms, thinks, takes the cards one by one.</summary>
        protected override IEnumerator Show()
        {
            var me = Visitor; yield return Random.Range(.5f, 2f);
            while (true)
            {
                Tidy(); _settled = false; _got.Clear(); _game = new ScoundrelGame(new SeededRng(Random.Range(1, 1 << 30))); _game.StartRun(); Pile(); Say("card_shuffle"); Paint(); me.Visit(Root.TransformPoint(DeckAt)); yield return .5f; yield return Dealt();
                while (Running)
                {
                    me.LookAt(Root.TransformPoint(new Vector3(SlotX[Random.Range(0, 4)], Top, RoomZ)), 3); yield return Random.Range(1.3f, 3.8f); _script = null; var (slot, armed, avoid) = Think();
                    if (avoid) { me.Gesture(5); yield return .4f; yield return Flee(); continue; }
                    var c = _slot[slot]; me.LookAt(c.T.position, 1.5f); me.Visit(c.T.position); yield return .42f; int before = _game.Health; yield return Strike(slot, armed && _game.CanUseWeaponOn(_in[slot].Value)); _floats.Clear(); if (before - _game.Health > 7) me.Feel(Mood.Slump, 1.5f);
                }
                me.Feel(_game.State == RunState.Won ? Mood.Cheer : Mood.Slump, 2.5f); yield return Random.Range(4f, 8f);
            }
        }
        protected override void EndShow() { Tidy(); _settled = false; _got.Clear(); _game = new ScoundrelGame(Rng); Paint(); }
    }
}
