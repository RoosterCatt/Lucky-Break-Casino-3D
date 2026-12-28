using UnityEngine;

namespace Lbc
{
    /// <summary>Whoever sits without a table before him lays the hands on the own legs. Before, the arms were only turned by fixed angles: on a low bench that is a pair of hands in the air.</summary>
    public sealed partial class Person
    {
        private readonly float[] _lap = new float[2]; private bool Laps => _body != null && Pose == Pose.Sit && !_desk && Pull == null;
        private void LayHands(float dt)
        {
            if (_desk && Pose == Pose.Sit) { var d = _dC - T.position; if (d.x * d.x + d.z * d.z > 1.7f) NoDesk(); } /* the table he left does not hold his hands */
            bool sits = Laps && _change > .25f, stirs = _mood > 0 && _moodKind != Mood.Slump, glass = Arms == Arms.Glass; int way = Seed % 5; for (int i = 0; i < 2; i++)
            {
                // free for a gesture, for cheering and for the right hand of somebody who talks
                bool left = i == 0; var a = _arms[i]; bool away = _sign == 10 || _sign == 12 || _sign == 13 || stirs && !(_moodKind == Mood.Talk && left) || _gesture < 1 && (!left || _kind == 1 || _kind == 6); _lap[i] = Mathf.MoveTowards(_lap[i], sits && !away ? 1 : 0, dt * (away ? 3.2f : 1.9f)); if (!sits && Pose != Pose.Sit) _lap[i] = Mathf.MoveTowards(_lap[i], 0, dt * 3); float w = _lap[i] * _lap[i] * (3 - 2 * _lap[i]); if (w <= 0 || _bodyRoot == null) continue;
                Transform up = _b[a.Up], fore = _b[a.Fore], hand = _b[a.Hand]; Vector3 Hip(bool l) => _b[(int)(l ? J.LegL : J.LegR)].position; Vector3 Knee(bool l) => _b[(int)(l ? J.ShinL : J.ShinR)].position;
                var leg = (Knee(left) - Hip(left)).normalized; var side = T.right * (left ? -1 : 1); var top = Vector3.Cross(leg, T.right); if (top.y < 0) top = -top; float at = .64f + (Seed + i * 3) % 4 * .05f, over = .083f, inward = 14 + Seed % 3 * 6; var to = Vector3.Lerp(Hip(left), Knee(left), at) + side * .012f; Vector3 palm = -top; var g = Grip.Flat;
                if (way == 1 || way == 3 && !glass) { /* one hand in the other */ to = (Vector3.Lerp(Hip(true), Knee(true), .5f) + Vector3.Lerp(Hip(false), Knee(false), .5f)) / 2 + side * .022f; over = left ? .070f : .098f; inward = 58; if (left && glass) inward = 30; }
                if (glass && !left) { to = Vector3.Lerp(Hip(false), Knee(false), .74f) - side * .01f; over = .118f; inward = 8; palm = -T.right - top * .25f; g = Grip.Loose; }
                to += top * (over * _k); var f = Quaternion.AngleAxis(left ? inward : -inward, top) * leg; var hr = Quaternion.Slerp(hand.rotation, Turned(left, f, palm), w); a.G = g; var from = hand.position + hand.rotation * Point(a) * _k;
                var goal = Vector3.Lerp(from, to, w); var s = up.position; var d = goal - hr * Point(a) * _k - s; float len = d.magnitude, most = (_upper + _fore) * .995f; if (len > most) { d *= most / len; len = most; } if (len < .08f) continue; var dir = d / len;
                var pole = Vector3.ProjectOnPlane(Vector3.down * .6f + side * .5f - T.forward * .7f, dir).normalized; float c = Mathf.Clamp((_upper * _upper + len * len - _fore * _fore) / (2 * _upper * len), -1, 1); var u = dir * c + pole * Mathf.Sqrt(1 - c * c); var v = (d - u * _upper).normalized; var ax = Vector3.Cross(u, v); if (ax.sqrMagnitude < 1e-6f) ax = -T.right; ax.Normalize();
                Quaternion ru = Quaternion.LookRotation(Vector3.Cross(ax, -u), -u), rf = Quaternion.LookRotation(Vector3.Cross(ax, -v), -v); float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(rf * Vector3.right, v), Vector3.ProjectOnPlane(hr * Vector3.right, v), v); rf = Quaternion.AngleAxis(Mathf.Clamp(roll, -110, 110) * .4f, v) * rf; var r1 = fore.rotation; up.rotation = Quaternion.Slerp(up.rotation, ru, w); fore.rotation = Quaternion.Slerp(r1, rf, w); hand.rotation = hr;
            }
        }
    }
}
