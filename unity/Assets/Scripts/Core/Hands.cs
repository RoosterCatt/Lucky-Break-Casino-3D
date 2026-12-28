using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>Shape of the fingers.</summary>
    public enum Grip { Loose, Flat, Pinch, Fist }

    /// <summary>
    /// Arms that go to real places: hands rest on the table, take chips and cards, carry them and let go. A thing in the hand moves on exactly the
    /// way of the hand. Shoulder and elbow are worked out from the place of the hand, the upper body leans only as far as the arm is too short.
    /// </summary>
    public sealed partial class Person
    {
        internal sealed class Step { public Vector3 To; public Quaternion? Rot; public Grip G; public float Long = .5f, Arc = .04f, T = -1; public Transform Carry; public Vector3 CarryTo; public Quaternion? CarryRot; public Action Begin, End; public Vector3 From, C0; public Quaternion R0, Cr0; }
        private sealed class Arm
        {
            public bool Left; public readonly List<Step> Todo = new List<Step>(); public Vector3 At, Rest, Free; public Quaternion Rot = Quaternion.identity, RestRot = Quaternion.identity; public Grip RestGrip = Grip.Flat, G = Grip.Loose; public float W, Quiet, Drum, Riffle; /* where the elbow points, only for signals */ public Vector3? Pole; public readonly float[] Shape = new float[4], Sent = new float[4]; public bool Known, Off;
            public Transform Fol; public Vector3 FolBy; public float FolT; public int Up, Fore, Hand;
        }
        private readonly Arm[] _arms = { new Arm { Left = true, Up = (int)J.ArmL, Fore = (int)J.ForeL, Hand = (int)J.HandL }, new Arm { Up = (int)J.ArmR, Fore = (int)J.ForeR, Hand = (int)J.HandR } };
        private bool _desk; private Vector3 _dC, _dF, _dR; private float _fid, _reachX, _reachY, _dIn; private bool _rail; private float _half = 1; private bool _staff; private int _lastFid = -1; private Transform _glass; private Vector3 _glassAt; private Vector3? _stock; private Transform _stockTop; private float _k = 1;
        /// <summary>The hands do something that must not be cut off.</summary>
        public bool HandsBusy => _arms[0].Todo.Count > 0 || _arms[1].Todo.Count > 0;
        /// <summary>Hands belong on a table now.</summary>
        public bool AtDesk => _desk;

        // ---- orders

        /// <summary>From now on the hands lie on the edge of a table: middle between the hands (on the surface), direction the person looks. staff = a dealer.</summary>
        public void Desk(Vector3 edge, Vector3 forward, bool staff = false, float felt = .07f, bool rail = false, float half = 1) { if (_body == null) return; _desk = true; _staff = staff; _dIn = felt; _rail = rail; _half = half; foreach (var h in _held) if (h != null) h.SetActive(false); _dC = edge; _dF = forward.normalized; _dR = Vector3.Cross(Vector3.up, _dF); _fid = Rnd(.5f, 4); _stock = null; Settle(0); foreach (var a in _arms) { a.At = a.Rest; a.Rot = a.RestRot; a.Known = a.W > .02f; } }
        /// <summary>Where the own chips of the person lie, and the ones on top that are played with.</summary>
        public void Stock(Vector3? at, Transform top = null) { _stock = at; _stockTop = top; }
        /// <summary>A place on the table seen from the person: so far to the right, so far behind the beginning of the felt.</summary>
        public Vector3 OnDesk(float right, float ahead) => _dC + _dR * Mathf.Clamp(right, -_half - .05f, _half + .02f) + _dF * (_dIn + ahead);
        /// <summary>The same, counted from the middle of the edge.</summary>
        public Vector3 OnRail(float right, float ahead) => OnDesk(right, ahead - _dIn);
        /// <summary>The same place, or the nearest one that the person reaches from the chair.</summary>
        public Vector3 InReach(Vector3 to, float far) { var d = to - _dC; d.y = 0; float a = Mathf.Max(_dIn + .05f, Vector3.Dot(d, _dF)), r = Vector3.Dot(d, _dR); d = _dF * a + _dR * r; if (d.magnitude > far) d = d.normalized * far; var p = _dC + d; p.y = to.y; return p; }
        /// <summary>The own drink stands on the table; the person drinks from it now and then.</summary>
        public void PutGlass(GameObject glass, Vector3 at) { if (_glass != null) UnityEngine.Object.Destroy(_glass.gameObject); if (!_desk) { UnityEngine.Object.Destroy(glass); return; } _glass = glass.transform; _glass.position = _glassAt = at; }
        public void NoDesk() { _desk = false; _fan = null; Drop(); foreach (var a in _arms) a.Fol = null; _stock = null; if (_glass != null) { UnityEngine.Object.Destroy(_glass.gameObject); _glass = null; } foreach (var h in _held) if (h != null) h.SetActive(!_far); }
        /// <summary>Ends everything the hands do; what they carry lies at its goal.</summary>
        public void Drop() { foreach (var a in _arms) while (a.Todo.Count > 0) { var s = a.Todo[0]; a.Todo.RemoveAt(0); if (s.T < 0) s.Begin?.Invoke(); if (s.Carry != null) { s.Carry.position = s.CarryTo; if (s.CarryRot.HasValue) s.Carry.rotation = s.CarryRot.Value; } s.End?.Invoke(); } }
        internal Step Reach(bool left, Vector3 to, float seconds, Grip g, float arc = .05f, Action end = null) { var s = new Step { To = to, Long = Mathf.Max(.05f, seconds), G = g, Arc = arc, End = end }; _arms[left ? 0 : 1].Todo.Add(s); return s; }
        internal Step Wait(bool left, float seconds, Grip g, Action end = null) { var l = _arms[left ? 0 : 1].Todo; return Reach(left, l.Count > 0 ? l[l.Count - 1].To : _arms[left ? 0 : 1].At, seconds, g, 0, end); }
        /// <summary>Takes a thing, carries it to a place (world) and lets go. The hand keeps the place at which it took hold.</summary>
        internal void Carry(bool left, Transform t, Vector3 from, Vector3 to, Quaternion? turn, float go, float carry, float arc, Action begin = null, Action end = null, float over = .012f, Grip g = Grip.Pinch)
        {
            var up = Vector3.up * over; Reach(left, from + up, go, g == Grip.Pinch ? Grip.Loose : g, .05f); Wait(left, .13f, g); var s = Reach(left, to + up, carry, g, arc, end); s.Carry = t; s.CarryTo = to; s.CarryRot = turn; s.Begin = begin; Wait(left, .1f, g == Grip.Pinch ? Grip.Loose : g);
        }
        /// <summary>Cards that are held in the left hand before the eyes; null = none any more.</summary>
        public void Fan(Transform cards) { _fan = _desk ? cards : null; var l = _arms[0]; l.Todo.Clear(); l.Off = false; l.Drum = 0; if (cards == null && _desk) Lay(l, .14f, 0, 30, Grip.Flat); }
        private Transform _fan;
        /// <summary>How cards stand in the hand: faces to the eyes, a little tilted back.</summary>
        private void HoldFan(Arm a, float dt)
        {
            if (_fan.childCount == 0) { Fan(null); return; } var hand = _dC + _dF * .05f + Vector3.up * (.17f + .008f * Mathf.Sin(_t * .7f)) - _dR * .09f; float q = 1 - Mathf.Exp(-dt * 6); a.At = Vector3.Lerp(a.At, hand, q); a.Rot = Quaternion.Slerp(a.Rot, Turned(true, (Vector3.up * .75f + _dF * .35f + _dR * .55f).normalized, (_dR * .5f - _dF * .8f).normalized), q); a.G = Grip.Pinch;
            var look = (HeadAt - a.At - Vector3.up * .1f).normalized; var rise = Vector3.ProjectOnPlane(Vector3.up, look).normalized; _fan.SetPositionAndRotation(a.At + rise * .045f, Quaternion.LookRotation(rise, -look));
        }
        /// <summary>The hand goes along with something that is moved by the game itself.</summary>
        public void Follow(Transform t, float seconds) { if (_body == null) return; var a = _arms[1]; if (_fan == null && !_shoe.HasValue && a.Fol != t && _arms[0].W > .5f && a.W > .5f && (_arms[0].At - t.position).sqrMagnitude + .02f < (a.At - t.position).sqrMagnitude) a = _arms[0]; if (_fan == null && a.Fol != null && a.FolT > .05f && a.Fol != t) { var b = _arms[0]; if (b.Fol == null && !_shoe.HasValue && _b[1] != null && (t.position - T.position).x * _dR.x + (t.position - T.position).z * _dR.z < 0) a = b; } a.Fol = t; a.FolT = seconds + .12f; a.FolBy = Vector3.up * .014f; a.Todo.Clear(); if (_shoe.HasValue) _shoeT = 1.1f; }
        /// <summary>One card out of the shoe to its place: the left hand pushes it out, the right one brings it.</summary>
        internal void Deal(Transform card, Vector3 shoe, Vector3 to, Quaternion turn) { _shoeT = 1.6f; float far = (to - shoe).magnitude; Reach(false, shoe + Vector3.up * .014f, .24f, Grip.Loose, .03f); Wait(false, .06f, Grip.Pinch); var s = Reach(false, to + Vector3.up * .014f, .26f + far * .16f, Grip.Pinch, .06f); s.Carry = card; s.CarryTo = to; s.CarryRot = turn; }
        /// <summary>A short touch of a place on the table with the nearer hand.</summary>
        public void Visit(Vector3 at) { if (!_desk) return; bool left = _fan == null && Vector3.Dot(at - T.position, _dR) < -.05f; var a = _arms[left ? 0 : 1]; if (a.Todo.Count > 3) return; if (!HandsBusy) a.Todo.Clear(); a.Fol = null; Reach(left, at + Vector3.up * .02f, .3f, Grip.Loose, .04f); Wait(left, .1f, Grip.Pinch); }
        private Vector3? _shoe; private float _shoeT;
        /// <summary>A dealer with a shoe keeps the left hand on it while cards come out.</summary>
        public void Shoe(Vector3 at) => _shoe = at;
        public void Tap(int times = 2) { var a = _arms[1]; if (!_desk || a.Todo.Count > 0) return; var p = _dC + _dF * .13f + _dR * .1f; Reach(false, p + Vector3.up * .05f, .3f, Grip.Pinch); for (int i = 0; i < times; i++) { Reach(false, p + Vector3.up * .005f, .11f, Grip.Pinch, 0); Reach(false, p + Vector3.up * .05f, .13f, Grip.Pinch, 0); } }
        private bool DeskGesture(int kind)
        {
            if (!_desk || kind >= 6) return false; if (HandsBusy || _arms[1].Fol != null) return true; float x = Rnd(-.12f, .12f);
            switch (kind)
            {
                case 0: Reach(false, _dC + _dF * .3f + _dR * x + Vector3.up * .02f, .4f, Grip.Loose, .06f); Wait(false, .25f, Grip.Flat); break;
                case 1: foreach (bool l in new[] { true, false }) { if (l && _fan != null) continue; Reach(l, _dC + _dF * .26f + _dR * (l ? -.2f : .2f) + Vector3.up * .02f, .4f, Grip.Flat, .04f); Reach(l, _dC + _dF * .1f + _dR * (l ? -.26f : .26f) + Vector3.up * .01f, .5f, Grip.Flat, .02f); } break;
                case 2: Tap(); break;
                case 3: Drink(); break;
                case 4: Reach(false, _dC + _dF * .1f + _dR * .3f + Vector3.up * .3f, .3f, Grip.Fist, .05f); Reach(false, _dC + _dF * .5f + _dR * .05f + Vector3.up * .2f, .22f, Grip.Flat, .05f); Wait(false, .3f, Grip.Flat); break;
                case 5: Reach(false, _dC + _dF * .42f + _dR * .3f + Vector3.up * .01f, .45f, Grip.Flat, .06f); Reach(false, _dC + _dF * .34f - _dR * .12f + Vector3.up * .01f, .6f, Grip.Flat, 0); break;
            }
            return true;
        }
        private void Drink()
        {
            if (_glass == null || _fan != null || HandsBusy) return; var back = _glass.rotation; var up = Vector3.up;
            // taken from the side; before the face the fingers point across, so that the eyes stay free
            var palm = (_dR * .9f - _dF * .3f).normalized; var low = Turned(true, (_dF * .9f + _dR * .35f - up * .1f).normalized, palm); var face = (_dR * .35f - _dF * .9f).normalized; var high = Turned(true, (_dR * .9f + _dF * .3f + up * .1f).normalized, face);
            var lean = Quaternion.AngleAxis(-32, _dR) * back; var cup = Mouth + _dF * .045f - up * .095f; var grip = _glassAt + up * .05f - palm * .03f; var sip = cup + lean * Quaternion.Inverse(back) * (up * .05f) - face * .03f;
            Reach(true, grip - palm * .05f, .5f, Grip.Loose, .03f).Rot = low; Reach(true, grip, .16f, Grip.Fist, 0).Rot = low; var s = Reach(true, sip, .85f, Grip.Fist, .01f); s.Rot = high; s.Carry = _glass; s.CarryTo = cup; s.CarryRot = lean;
            Wait(true, Rnd(.7f, 1.3f), Grip.Fist).Rot = high; s = Reach(true, grip, .85f, Grip.Fist, .01f); s.Rot = low; s.Carry = _glass; s.CarryTo = _glassAt; s.CarryRot = back; Reach(true, grip - palm * .05f, .2f, Grip.Loose, 0).Rot = low;
        }
        private Vector3 Mouth => _b[(int)J.Head].position + T.forward * .1f + Vector3.up * .03f * _k;

        // ---- small habits

        private static Quaternion Turned(bool left, Vector3 fingers, Vector3 palm) { palm = Vector3.ProjectOnPlane(palm, fingers).normalized; var z = Vector3.Cross(palm, fingers); return Quaternion.LookRotation(left ? z : -z, -fingers); }
        /// <summary>Palm down, fingers away from the body, turned in by some degrees and pointing down by some.</summary>
        private Quaternion Down(bool left, float inward, float pitch) { var f = Quaternion.AngleAxis(left ? inward : -inward, Vector3.up) * _dF; var right = Vector3.Cross(Vector3.up, f); var q = Quaternion.AngleAxis(pitch, right); return Turned(left, q * f, q * Vector3.down); }
        private void Lay(Arm a, float side, float ahead, float inward, Grip g, float lift = 0, float pitch = 4) { if (a.Left && _fan != null) return; if (_rail) ahead = Mathf.Min(ahead, .02f); side = Mathf.Min(side, Mathf.Max(.05f, _half - .05f)); a.Rest = _dC + _dR * (a.Left ? -side : side) + _dF * ahead + Vector3.up * (lift + .008f); a.RestRot = Down(a.Left, inward, pitch); a.RestGrip = g; a.Off = false; a.Drum = a.Riffle = 0; a.Todo.Add(new Step { To = a.Rest, Rot = a.RestRot, G = g, Long = Rnd(.55f, 1), Arc = .035f }); }
        /// <summary>The hand rests on the own leg.</summary>
        private void Lap(Arm a) { if (a.Left && _fan != null) return; if (Pose != Pose.Sit) { Lay(a, .2f, 0, 20, Grip.Flat); return; } Lay(a, .13f, 0, 14, Grip.Flat, 0, 8); var p = T.position + _dF * .29f + _dR * (a.Left ? -.16f : .16f); p.y = SeatHeight + .175f; a.Rest = p; a.Todo[a.Todo.Count - 1].To = p; }
        /// <summary>Chooses how the hands lie for the next seconds; never the same twice.</summary>
        private void Settle(int kind)
        {
            var l = _arms[0]; var r = _arms[1]; _lastFid = kind; switch (kind)
            {
                case 0: Lay(l, Rnd(.12f, .2f), 0, Rnd(18, 42), Grip.Flat); Lay(r, Rnd(.12f, .2f), Rnd(0, .02f), Rnd(18, 42), Grip.Flat); break;
                case 1: Lay(l, .035f, .01f, 58, Grip.Loose); Lay(r, .03f, .035f, 52, Grip.Loose, .026f); break; // one hand over the other
                case 2: Lay(l, Rnd(.16f, .24f), 0, 30, Grip.Loose); r.Drum = Rnd(1.5f, 3); break;
                case 3: if (_stock.HasValue) { Lay(l, .1f, 0, 48, Grip.Flat); r.Rest = _stock.Value + Vector3.up * .035f; r.RestRot = Down(false, 12, 48); r.RestGrip = Grip.Pinch; r.Off = false; r.Todo.Add(new Step { To = r.Rest, Rot = r.RestRot, G = Grip.Loose, Long = .6f, Arc = .03f }); r.Riffle = Rnd(3, 6); } else Settle(0); break;
                case 4: Lay(l, .06f, .01f, 62, Grip.Flat); r.Off = false; r.Drum = r.Riffle = 0; r.RestGrip = Grip.Fist; r.Rest = Vector3.zero; break; // chin on the hand; the place follows the head
                case 5: Lay(l, .1f, .0f, 55, Grip.Loose); Lap(r); break; // one hand in the lap
                case 6: Lap(l); Lay(r, .06f, .01f, 55, Grip.Flat); break;
                case 7: Lay(l, .17f, _dIn + .06f, 35, Grip.Flat); Lay(r, .1f, 0, 50, Grip.Loose); break; // one hand on the felt
                case 8: Lay(l, .3f, .0f, 6, Grip.Flat, 0, 14); Lay(r, .3f, .0f, 6, Grip.Flat, 0, 14); break; // both hands wide on the edge
                case 9: Lay(l, .17f, .16f, 22, Grip.Flat); Lay(r, .17f, .16f, 22, Grip.Flat); break; // open hands on the felt, the way dealers show them empty
            }
        }
        private static readonly int[] ChairWays = { 0, 1, 2, 3, 3, 3, 4, 5, 6, 7, 0 }, RailWays = { 0, 1, 8, 5, 6 };
        /// <summary>For test pictures: everybody keeps this habit.</summary>
        internal static int Always = -1;
        private void Habit(float dt)
        {
            if (!_desk || (_fid -= dt) > 0 || HandsBusy || _arms[1].Fol != null || _arms[1].FolT > 0) return; _fid = Rnd(2.4f, 6.5f); int k; if (_staff) { int[] of = { 0, 1, 8, 9, 0, 1 }; k = of[_r.Next(of.Length)]; if (_shoe.HasValue && _shoeT > 0) return; }
            else { int[] of = _rail ? RailWays : ChairWays; k = of[_r.Next(of.Length)]; if (_glass != null && _r.Next(6) == 0) { Drink(); return; } } if (k == _lastFid) k = 0; if (Always >= 0) { k = Always; if (k == 20) { Drink(); return; } } Settle(k);
        }

        // ---- every frame

        private void MoveHands(float dt)
        {
            if (_body == null || dt <= 0) return; if (_desk && (Pose == Pose.Walk || Pose == Pose.Floor || _gt >= 0)) NoDesk(); Habit(dt); if (_shoeT > 0) _shoeT -= dt; bool signs = Signing(dt);
            foreach (var a in _arms)
            {
                if (signs && SignHand(a, dt)) continue; bool any = a.Todo.Count > 0 || a.Fol != null; bool loose = _mood > 0 && (_moodKind == Mood.Cheer || _moodKind == Mood.Clap) && !any; a.W = Mathf.MoveTowards(a.W, any || _desk && !a.Off && !loose ? 1 : 0, dt * (any ? 3.4f : 2.2f)); if (!a.Known && a.W > 0) { if (a.Free == Vector3.zero) a.Free = a.Rest; a.At = a.Free; a.Known = true; } if (a.W <= 0) { a.Known = false; a.G = a.Off && _desk ? Grip.Flat : Grip.Loose; }
                if (a.Fol != null) { a.FolT -= dt; if (a.FolT <= 0 || !a.Fol.gameObject.activeInHierarchy) { a.Fol = null; if (_desk && !_shoe.HasValue) Lay(a, .16f, .1f, 25, Grip.Flat); else if (_desk) Lay(a, .1f, .14f, 25, Grip.Loose); _fid = Mathf.Max(_fid, 1.2f); } else { var to = a.Fol.position + a.FolBy; a.At = Vector3.MoveTowards(a.At, Vector3.Lerp(a.At, to, 1 - Mathf.Exp(-dt * 20)), 5.5f * dt); a.Rot = Quaternion.Slerp(a.Rot, Toward(a, to, 34), 1 - Mathf.Exp(-dt * 12)); a.G = Grip.Pinch; } continue; }
                if (a.Left && _shoe.HasValue && _shoeT > 0 && a.Todo.Count == 0) { var to = _shoe.Value + Vector3.up * (.012f + .012f * Mathf.Sin(_t * 9)); a.At = Vector3.Lerp(a.At, to, 1 - Mathf.Exp(-dt * 9)); a.Rot = Quaternion.Slerp(a.Rot, Toward(a, to, 28), 1 - Mathf.Exp(-dt * 9)); a.G = Grip.Loose; continue; }
                if (a.Left && _fan != null && a.Todo.Count == 0) { HoldFan(a, dt); continue; }
                float left = dt; while (a.Todo.Count > 0 && left > 0)
                {
                    var s = a.Todo[0]; if (s.T < 0) { s.T = 0; s.Begin?.Invoke(); if (a.Todo.Count == 0 || a.Todo[0] != s) break; s.From = a.At; s.R0 = a.Rot; if (s.Carry != null) { s.C0 = s.Carry.position; s.Cr0 = s.Carry.rotation; } a.G = s.G; }
                    float use = Mathf.Min(left, s.Long - s.T); s.T += use; left -= use; float k = Mathf.Clamp01(s.T / s.Long), e = k * k * k * (10 + k * (6 * k - 15)); var up = Vector3.up * (Mathf.Sin(k * Mathf.PI) * s.Arc); a.At = Vector3.LerpUnclamped(s.From, s.To, e) + up; a.Rot = Quaternion.Slerp(s.R0, s.Rot ?? Toward(a, s.To, 38), e);
                    if (s.Carry != null) { s.Carry.position = Vector3.LerpUnclamped(s.C0, s.CarryTo, e) + up; if (s.CarryRot.HasValue) s.Carry.rotation = Quaternion.Slerp(s.Cr0, s.CarryRot.Value, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, .95f, k))); } if (k >= 1) { a.Todo.Remove(s); s.End?.Invoke(); if (a.Todo.Count == 0 && _desk) { bool home = (a.At - a.Rest).sqrMagnitude < .0004f; if (!home && !a.Off && a.Rest != Vector3.zero) a.Todo.Add(new Step { To = a.Rest, Rot = a.RestRot, G = a.RestGrip, Long = Rnd(.6f, .85f), Arc = .04f }); } }
                }
                if (a.Todo.Count == 0 && _desk && !a.Off)
                {
                    if (a.Rest == Vector3.zero) { var chin = _b[(int)J.Head].position + T.forward * .06f - Vector3.up * .085f; float q = 1 - Mathf.Exp(-dt * 5); a.At = Vector3.Lerp(a.At, chin, q); a.Rot = Quaternion.Slerp(a.Rot, Turned(a.Left, (Vector3.up - _dR * .5f - T.forward * .25f).normalized, -T.forward), q); a.G = Grip.Fist; }
                    else if (a.Riffle > 0 && _stockTop != null) { a.Riffle -= dt; float c = Mathf.Repeat(a.Riffle, 1.15f) / 1.15f, h = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Sin(c * Mathf.PI) * 1.5f)) * .04f; a.At = a.Rest + Vector3.up * h; a.G = h > .003f ? Grip.Pinch : Grip.Loose; _stockTop.localPosition = Vector3.up * h; }
                    else if (_mood > 0 && _moodKind == Mood.Talk) { float n = Mathf.PerlinNoise(_t * 1.1f, _seed + (a.Left ? 5 : 0)), m = Mathf.PerlinNoise(_seed, _t * .9f + (a.Left ? 5 : 0)); var to = a.Rest + Vector3.up * Mathf.Max(0, n - .35f) * .34f + _dR * (m - .5f) * .2f + _dF * (n - .5f) * .1f; float q = 1 - Mathf.Exp(-dt * 6); a.At = Vector3.Lerp(a.At, to, q); a.Rot = Quaternion.Slerp(a.Rot, a.RestRot * Quaternion.Euler(0, (a.Left ? 70 : -70) * Mathf.Max(0, n - .35f) * 1.8f, 0), q); a.G = Grip.Loose; }
                    else { a.At = Vector3.Lerp(a.At, a.Rest, 1 - Mathf.Exp(-dt * 6)); a.Rot = Quaternion.Slerp(a.Rot, a.RestRot, 1 - Mathf.Exp(-dt * 6)); a.G = a.RestGrip; }
                    if (a.Drum > 0) a.Drum -= dt;
                }
            }
        }
        /// <summary>Hand over the table with the fingers in the direction of the reach.</summary>
        private Quaternion Toward(Arm a, Vector3 to, float pitch) { var s = T.position + T.right * (a.Left ? -.17f : .17f); var f = to - s; f.y = 0; var fwd = T.forward; f = Vector3.Slerp(fwd, f.sqrMagnitude < .01f ? fwd : f.normalized, .75f); var right = Vector3.Cross(Vector3.up, f); var q = Quaternion.AngleAxis(pitch, right); return Turned(a.Left, q * f, q * Vector3.down); }

        private Transform _bodyRoot; private float _upper, _fore;
        /// <summary>Lean and turn of the upper body that bring the shoulder near enough to the hand.</summary>
        private void Stretch(float dt, out float lean, out float twist)
        {
            float x = 0, y = 0; if (_bodyRoot == null) { _bodyRoot = _b[0].parent; _k = _bodyRoot.lossyScale.x; _upper = -_b[(int)J.ForeR].localPosition.y * _k; _fore = -_b[(int)J.HandR].localPosition.y * _k; }
            if (_arms[0].W + _arms[1].W > .01f)
            {
                var piv = _b[(int)J.Torso].position; var right = _bodyRoot.right; /* the body is turned by 180 degrees in its frame */ foreach (var a in _arms) { if (a.W < .05f || _sign > 0) continue; /* a signal is made upright */ var s0 = _bodyRoot.TransformVector(_b[a.Up].localPosition); var wrist = a.At - a.Rot * Point(a) * _k; float most = (_upper + _fore) * .95f, l = 0; while (l < (Pose == Pose.Sit ? 27 : 34) && (wrist - piv - Quaternion.AngleAxis(-l, right) * s0).sqrMagnitude > most * most) l += 3; if (l > 0) { x = Mathf.Max(x, l * a.W); y += (a.Left ? 1 : -1) * Mathf.Min(l * .55f, 16) * a.W; } }
                if (_desk && !_staff && _arms[1].Rest == Vector3.zero && _arms[1].W > .5f && _arms[1].Todo.Count == 0) x = Mathf.Max(x, 13);
            }
            float k = 1 - Mathf.Exp(-dt * 7); _reachX = Mathf.Lerp(_reachX, x, k); _reachY = Mathf.Lerp(_reachY, y, k); lean = -_reachX; twist = _reachY;
        }
        /// <summary>The place of the hand that touches things: under the palm, or between thumb and first finger.</summary>
        private static Vector3 Point(Arm a) { var p = Vector3.Lerp(new Vector3(-.03f, -.085f, 0), new Vector3(-.072f, -.1f, -.034f), Mathf.Max(a.Shape[2], a.Shape[3] * .5f)); if (!a.Left) p.x = -p.x; return p; }

        private void PlaceHands(float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                var a = _arms[i]; float q = 1 - Mathf.Exp(-dt * 13), beat = a.Drum > 0 && a.Todo.Count == 0 ? .5f + .5f * Mathf.Sin(_t * 17) : 0; for (int k = 1; k < 4; k++) a.Shape[k] = Mathf.Lerp(a.Shape[k], k == 1 ? a.G == Grip.Flat ? 1 - beat * .55f : a.G == Grip.Loose ? .55f : 0 : (int)a.G == k ? 1 : 0, q);
                Transform up = _b[a.Up], fore = _b[a.Fore], hand = _b[a.Hand]; a.Free = hand.position + hand.rotation * Point(a) * _k; if (a.W <= 0) { if (!a.Known) a.Rot = hand.rotation; continue; }
                float w = a.W * a.W * (3 - 2 * a.W); Quaternion hr = Quaternion.Slerp(hand.rotation, a.Rot, w); var at = Vector3.Lerp(a.Free, a.At, w); var s = up.position; var wrist = at - hr * Point(a) * _k; var d = wrist - s; float len = d.magnitude, most = (_upper + _fore) * .995f; if (len > most) { d *= most / len; len = most; } if (len < .08f) continue; var dir = d / len;
                // the elbow hangs down, a little out and back
                var pole = Vector3.down + T.right * (a.Left ? -.55f : .55f) - T.forward * .25f; if (_desk && _rail) pole = Vector3.Lerp(pole, Vector3.up * .5f + T.right * (a.Left ? -.8f : .8f), Mathf.InverseLerp(.02f, .16f, _dC.y - at.y)); /* over the high wall */ if (a.Pole.HasValue) pole = a.Pole.Value; pole = Vector3.ProjectOnPlane(pole, dir).normalized; float c = Mathf.Clamp((_upper * _upper + len * len - _fore * _fore) / (2 * _upper * len), -1, 1), sn = Mathf.Sqrt(1 - c * c); var u = dir * c + pole * sn; var v = (d - u * _upper).normalized; var ax = Vector3.Cross(u, v); if (ax.sqrMagnitude < 1e-6f) ax = -T.right; ax.Normalize();
                Quaternion ru = Quaternion.LookRotation(Vector3.Cross(ax, -u), -u), rf = Quaternion.LookRotation(Vector3.Cross(ax, -v), -v); float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(rf * Vector3.right, v), Vector3.ProjectOnPlane(hr * Vector3.right, v), v); rf = Quaternion.AngleAxis(Mathf.Clamp(roll, -110, 110) * .4f, v) * rf;
                var r0 = up.rotation; var r1 = fore.rotation; up.rotation = Quaternion.Slerp(r0, ru, w); fore.rotation = Quaternion.Slerp(r1, rf, w); hand.rotation = hr;
            }
            if (_lod > 1) return; var body = _body[_lod]; int b0 = _shapes[_lod]; if (b0 < 0) return; for (int i = 0; i < 2; i++) for (int k = 1; k < 4; k++) { float v = Mathf.Round(_arms[i].Shape[k] * 50) * 2; if (_arms[i].Sent[k] == v && _sentLod == _lod) continue; _arms[i].Sent[k] = v; body.SetBlendShapeWeight(b0 + i * 3 + k - 1, v); } _sentLod = _lod;
        }
        private int _sentLod = -1; private readonly int[] _shapes = { -1, -1 };

        // ---- finger shapes, worked out from the points of the hand when a model is used for the first time

        private void Fingers() { for (int l = 0; l < 2; l++) { var m = _body[l].sharedMesh; if (_body[l] == _body[Mathf.Max(0, l - 1)] && l > 0) continue; int at = m.GetBlendShapeIndex("hand_l_flat"); if (at < 0 && m.isReadable) { Shape(m, _body[l].bones); at = m.GetBlendShapeIndex("hand_l_flat"); } _shapes[l] = at; } }
        private static void Shape(Mesh m, Transform[] bones)
        {
            var pos = m.vertices; var nrm = m.normals; var bw = m.boneWeights; var bind = m.bindposes; foreach (bool left in new[] { true, false })
            {
                int b = Array.FindIndex(bones, x => x != null && x.name == (left ? "hand_l" : "hand_r")); if (b < 0) return; var to = bind[b]; var back = to.inverse; var idx = new List<int>(); var p = new List<Vector3>(); float low = 0; float mx = left ? 1 : -1;
                for (int i = 0; i < pos.Length; i++) { var w = bw[i]; float t = (w.boneIndex0 == b ? w.weight0 : 0) + (w.boneIndex1 == b ? w.weight1 : 0) + (w.boneIndex2 == b ? w.weight2 : 0) + (w.boneIndex3 == b ? w.weight3 : 0); if (t < .5f) continue; var q = to.MultiplyPoint3x4(pos[i]); q.x *= mx; idx.Add(i); p.Add(q); low = Mathf.Min(low, q.y); }
                float k = -low / .134f;
                foreach (var shape in new[] { "flat", "pinch", "fist" })
                {
                    var dp = new Vector3[pos.Length]; var dn = new Vector3[pos.Length]; for (int i = 0; i < idx.Count; i++)
                    {
                        var q = p[i] / k; var n = to.MultiplyVector(nrm[idx[i]]); n.x *= mx; var q0 = q; var n0 = n; Bend(shape, ref q, ref n); if ((q - q0).sqrMagnitude < 1e-9f) continue; var d = (q - q0) * k; d.x *= mx; var e = n - n0; e.x *= mx; dp[idx[i]] = back.MultiplyVector(d); dn[idx[i]] = back.MultiplyVector(e);
                    }
                    m.AddBlendShapeFrame("hand_" + (left ? "l_" : "r_") + shape, 100, dp, dn, null);
                }
            }
        }
        // the hand in its own space (left hand of 13.4 cm): fingers down -y, palm to -x, thumb to -z
        private static void Bend(string shape, ref Vector3 q, ref Vector3 n)
        {
            var root = new Vector2(.0f, -.018f); bool thumb = q.z < -.012f && q.x < -.012f && q.y > -.09f && q.y > -.052f + q.x * .55f - .004f;
            if (thumb)
            {
                float along = Mathf.Clamp01((new Vector2(q.x, q.y) - root).magnitude / .035f - .35f); var c = new Vector3(-.012f, -.028f, -.024f); Quaternion r = shape == "flat" ? Quaternion.Euler(0, -44 * along, 0) * Quaternion.Euler(0, 0, 14 * along) : shape == "pinch" ? Quaternion.Euler(0, -4 * along, 14 * along) : Quaternion.Euler(0, -26 * along, 22 * along); q = c + r * (q - c); n = r * n; return;
            }
            int f = q.z < -.0175f ? 0 : q.z < .0035f ? 1 : q.z < .0235f ? 2 : 3; float off = f == 2 ? .012f : f == 3 ? .031f : 0; Vector3 kn = new Vector3(-.004f, -.08f + off * .6f, 0), pip = new Vector3(-.018f, -.112f + off, 0), dip = new Vector3(-.038f, -.125f + off, 0); if (q.y > kn.y + .012f) return;
            // how far along the finger, by its three pieces
            float On(Vector3 a, Vector3 b, Vector3 x) { var d = b - a; d.z = 0; return Vector3.Dot(new Vector3(x.x - a.x, x.y - a.y, 0), d) / d.sqrMagnitude; } float s0 = On(kn, pip, q), s1 = On(pip, dip, q), s2 = On(dip, new Vector3(-.058f, -.127f + off, 0), q); float w0 = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.25f, .3f, s0)), w1 = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.3f, .3f, s1)) * (s0 > .6f ? 1 : 0), w2 = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.3f, .3f, s2)) * (s0 > .6f ? 1 : 0);
            float a0, a1, a2; if (shape == "flat") { a0 = 12 + f; a1 = 27 + f * 2; a2 = 18; } else if (shape == "pinch") { a0 = f == 0 ? -24 : f == 1 ? -18 : 0; a1 = f < 2 ? 4 : 12; a2 = f < 2 ? 12 : 8; } else { a0 = -34; a1 = -22; a2 = -14; }
            Quaternion r2 = Quaternion.Euler(0, 0, a2 * w2), r1 = Quaternion.Euler(0, 0, a1 * w1), r0 = Quaternion.Euler(0, 0, a0 * w0); q = dip + r2 * (q - dip); q = pip + r1 * (q - pip); q = kn + r0 * (q - kn); n = r0 * (r1 * (r2 * n));
        }
    }

    /// <summary>Height of the furniture under a point, from the real shape of the model. Worked out once for a table.</summary>
    public sealed class Surface
    {
        private const float Cell = .02f; private readonly Dictionary<(int, int), float> _h; private readonly Transform _root;
        private readonly float _most;
        /// <param name="most">Everything above this height hangs or stands free and is no table.</param>
        public Surface(Transform root, Func<Transform, bool> skip, float most = 1.12f)
        {
            _h = new Dictionary<(int, int), float>(); _root = root; _most = most; foreach (var f in root.GetComponentsInChildren<MeshFilter>()) { var m = f.sharedMesh; if (m == null || !m.isReadable || skip(f.transform)) continue; var mx = root.worldToLocalMatrix * f.transform.localToWorldMatrix; var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i] = mx.MultiplyPoint3x4(v[i]); var t = m.triangles; for (int i = 0; i < t.Length; i += 3) Put(v[t[i]], v[t[i + 1]], v[t[i + 2]]); }
        }
        /// <summary>The same shape at another place: all tables of a kind are built alike, and to work one out takes up to 70 ms.</summary>
        public Surface(Transform root, Surface like) { _root = root; _most = like._most; _h = like._h; }
        internal string Unlike(Surface o) { int far = 0; float most = 0; foreach (var k in _h) if (!o._h.TryGetValue(k.Key, out float y)) far++; else most = Mathf.Max(most, Mathf.Abs(y - k.Value)); return $"{_h.Count} and {o._h.Count} points, {far} missing, most {most * 1000:0.00} mm"; }
        private void Put(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Mathf.Min(a.y, b.y, c.y) < .55f || Mathf.Max(a.y, b.y, c.y) > _most) return; float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-8f) return;
            for (int i = Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x) / Cell); i <= Mathf.FloorToInt(Mathf.Max(a.x, b.x, c.x) / Cell); i++) for (int j = Mathf.FloorToInt(Mathf.Min(a.z, b.z, c.z) / Cell); j <= Mathf.FloorToInt(Mathf.Max(a.z, b.z, c.z) / Cell); j++)
                { float x = (i + .5f) * Cell, z = (j + .5f) * Cell, u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, w = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d; if (u < -.05f || w < -.05f || u + w > 1.05f) continue; float y = u * a.y + w * b.y + (1 - u - w) * c.y; if (!_h.TryGetValue((i, j), out float o) || y > o) _h[(i, j)] = y; }
        }
        /// <summary>Height at a world point, or 0 where nothing is.</summary>
        public float At(Vector3 world) { var p = _root.InverseTransformPoint(world); return _h.TryGetValue((Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)), out float y) ? y : 0; }
        /// <summary>How far behind the middle of the rail the flat table begins.</summary>
        public float Felt(Vector3 edge, Vector3 forward) { for (float k = .02f; k < .26f; k += .01f) { float y = At(edge + forward * k); if (y > .5f && y < edge.y - .025f) return k + .02f; } return .07f; }
        /// <summary>The place just behind the edge of the table where somebody lays the hands, on the highest thing the hand covers.</summary>
        public Vector3? Edge(Vector3 body, Vector3 forward, float inside)
        {
            body.y = 0; for (float k = .1f; k < .75f; k += .01f) if (At(body + forward * k) > .6f) { var p = body + forward * (k + inside); for (float q = -.05f; q <= .07f; q += .02f) p.y = Mathf.Max(p.y, At(new Vector3(p.x, 0, p.z) + forward * q)); return p; } return null;
        }
    }
}
