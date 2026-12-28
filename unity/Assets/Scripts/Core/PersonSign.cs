using UnityEngine;

namespace Lbc
{
    /// <summary>The signals between friends as real movements: 1 to 9 the small ones, 10 to 18 the clear ones, in the order of Casino.Mob.Signals. The hands go to the ear, the nose, the neck of this very
    /// body, wherever the head looks; so one description is right for all ten models, standing and sitting.</summary>
    public sealed partial class Person
    {
        /// <summary>How long a signal is held.</summary>
        public const float SignLong = 2.8f; private int _sign; private float _signT;
        public int SignNow => _sign; public void Sign(int n) { if (n < 1 || n > 18) return; _sign = n; _signT = 0; _gesture = 9; }
        private bool Signing(float dt) { if (_sign == 0) return false; if ((_signT += dt) < SignLong + .5f) return true; _sign = 0; return false; }
        private float SignW => Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(_signT / .5f, (SignLong - _signT) / .5f)));

        /// <summary>The three that are done with the whole arm; the others bring the hand to a place.</summary>
        private void SignArms(ref float aL, ref float fL, ref float oL, ref float iL, ref float aR, ref float fR, ref float oR, ref float iR)
        {
            if (_sign != 10 && _sign != 12 && _sign != 13) return; float w = SignW, a, f, o, i, a2, f2; if (_sign == 10) { a = 36; a2 = 44; f = 98; f2 = 90; i = 64; o = 10; } else if (_sign == 12) { a = a2 = 158 + Mathf.Sin(_signT * 3) * 4; f = f2 = 12; i = 0; o = 28; } else { a = a2 = -14; f = f2 = 82; i = 62; o = 36; }
            aL = Mathf.Lerp(aL, a, w); aR = Mathf.Lerp(aR, a2, w); fL = Mathf.Lerp(fL, f, w); fR = Mathf.Lerp(fR, f2, w); oL = Mathf.Lerp(oL, o, w); oR = Mathf.Lerp(oR, o, w); iL = Mathf.Lerp(iL, i, w); iR = Mathf.Lerp(iR, i, w);
        }
        /// <summary>True: this hand belongs to the signal now.</summary>
        private bool SignHand(Arm a, float dt)
        {
            a.Pole = null; if (_sign == 0 || _sign == 12 || _sign == 10 || _sign == 13) return false; bool both = _sign == 6 || _sign == 7 || _sign == 9 || _sign == 14 || _sign == 15, only = _sign == 3; if (a.Left ? !both && !only : only) return false;
            float side = a.Left ? -1 : 1, beat = Mathf.Sin(_signT * 15), slow = Mathf.Sin(_signT * 5), go = Mathf.Clamp01((_signT - .5f) / (SignLong - 1)); var head = _b[(int)J.Head]; Vector3 F = head.forward, U = head.up, H = head.position; if (Vector3.Dot(F, T.forward) < 0) F = -F; var R = Vector3.Cross(U, F);
            Vector3 f = T.forward, u = Vector3.up, r = T.right, chest = (_b[(int)J.ArmL].position + _b[(int)J.ArmR].position) / 2, at, fingers, palm; var g = Grip.Loose; float k = _k;
            switch (_sign)
            {
                case 1: at = H + (R * .098f + U * (.035f + beat * .012f) + F * .005f) * k; fingers = U - R * .25f - F * .3f; palm = -R; break; // ear
                case 2: at = H + (F * .125f - U * .095f) * k; fingers = U - R * .7f - F * .1f; palm = -F; g = Grip.Fist; break; // chin
                case 3: at = chest + (f * .34f - u * .1f + r * .02f) * k; fingers = r + u * .1f; palm = -u - f * .3f; break; // watch
                case 4: at = chest + (f * .15f + u * .03f + r * (.03f + beat * .012f)) * k; fingers = u * .8f - r; palm = -f; g = Grip.Pinch; break; // collar
                case 5: at = H + (F * .15f + U * .005f + R * beat * .012f) * k; fingers = U - R * .6f; palm = -F; g = Grip.Pinch; break; // nose
                case 6: at = chest + (f * .32f - u * (a.Left ? .27f : .245f) + r * (a.Left ? -.03f : .03f + beat * .006f)) * k; fingers = a.Left ? r * .7f + f * .7f : -r - u * .35f + f * .2f; palm = a.Left ? -u : -u - f * .3f; g = a.Left ? Grip.Loose : Grip.Pinch; break; // ring
                case 7: if (a.Left) { at = chest + (f * .36f - u * .22f + r * .06f) * k; fingers = f * .5f + r; palm = -u; } else { var fore = _b[(int)J.ForeL].position; var wrist = _b[(int)J.HandL].position; at = Vector3.Lerp(wrist, fore, .12f + .22f * Mathf.Abs(slow)) + (u * .05f + f * .02f) * k; fingers = f - r * .5f; palm = -u; g = Grip.Pinch; } break; // sleeve
                case 8: at = H + (R * .085f - F * .075f + U * (-.05f + slow * .025f)) * k; fingers = -F - R * .5f + U * .25f; palm = -R + F * .3f; a.Pole = r + f * .4f - u * .2f; break; // neck
                case 9: float tap = Mathf.Max(0, Mathf.Sin(Mathf.Clamp01((go - .15f) / .7f) * Mathf.PI * 4)); at = chest + (f * .34f - u * (a.Left ? .3f : .245f - (1 - tap) * .06f) + r * (a.Left ? -.01f : .02f)) * k; fingers = a.Left ? r * .8f + f * .6f : f - r * .4f - u * .5f; palm = a.Left ? u : -u; g = a.Left ? Grip.Flat : Grip.Pinch; break; // chip on the open hand
                case 11: at = H + (U * (.195f - .05f * go) + F * Mathf.Lerp(.1f, -.1f, go) + R * .04f) * k; fingers = -F - R * .3f - U * .5f * go; palm = -U + F * .4f * (go - .5f); a.Pole = r + f * .5f; g = Grip.Loose; break; // hair
                case 14: at = H + (U * .075f - F * .135f + R * side * .035f) * k; fingers = -R * side + U * .25f; palm = F; a.Pole = r * side + u * .3f; g = Grip.Loose; break; // both behind the head
                case 15: at = chest + (f * .145f - u * .13f + r * side * .085f) * k; fingers = u - r * side * .5f; palm = -f; g = Grip.Fist; break; // jacket
                case 16: at = H + (F * .16f - U * .035f) * k; fingers = U - R * .8f; palm = -F; g = Grip.Flat; break; // yawn
                case 17: at = H + (U * .1f + F * .135f + R * Mathf.Lerp(.07f, -.05f, go)) * k; fingers = -R + U * .15f; palm = -F; a.Pole = r + f * .3f - u * .4f; g = Grip.Flat; break; // forehead
                default: at = H + (F * .24f - U * .1f + R * (.13f + slow * .05f)) * k; fingers = U - R * (.3f + Mathf.Sin(_signT * 11) * .35f); palm = -F - R; g = Grip.Flat; break; // fan
            }
            float want = Mathf.Clamp01(Mathf.Min(_signT / .5f, (SignLong - _signT) / .5f)); if (_sign == 1 || _sign == 5 || _sign == 2 || _sign == 4 || _sign == 11 || _sign >= 16) at += f * (Mathf.Sin(want * Mathf.PI) * .12f); if (_sign == 8 || _sign == 14) at += r * side * (Mathf.Sin(want * Mathf.PI) * .16f); // round the face, not through it
            a.At = at; a.Rot = Turned(a.Left, fingers.normalized, palm.normalized); a.G = g; a.W = want; a.Known = true; return true;
        }
    }
}
