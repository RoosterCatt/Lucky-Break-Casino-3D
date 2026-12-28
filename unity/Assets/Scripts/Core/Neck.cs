using UnityEngine;

namespace Lbc
{
    /// <summary>Head and shoulders of somebody who walks in first person. The view belongs to the mouse and moves at once; the shoulders come after it: when the head turns too far, and with the first step.</summary>
    public sealed class Neck
    {
        /// <summary>From here on the shoulders come along, and the end of the neck: with the key "Look around" the head goes that far.</summary>
        public const float Free = 60, End = 80;
        private float _body, _way, _last = float.NaN; private bool _comes, _held, _back;
        /// <summary>Somebody else turned the player (a door, a lift, a chair): head and shoulders point there.</summary>
        private void See(float yaw) { if (yaw == _last) return; _last = _body = _way = yaw; _comes = _held = _back = false; }
        /// <summary>Where the shoulders point.</summary>
        public float Body(float yaw) { See(yaw); return _body; }
        /// <summary>The head against the shoulders, degrees to the right.</summary>
        public float Head(float yaw) { See(yaw); return Mathf.DeltaAngle(_body, yaw); }
        /// <summary>Where "forward" leads: the view, and while the key is held the way from before.</summary>
        public float Way => _way;
        /// <summary>The eyes sit in front of the neck: turning the head moves them a little to the side.</summary>
        public Vector3 Eyes(float yaw) { See(yaw); var f = Vector3.forward * .07f; return Quaternion.Euler(0, yaw, 0) * f - Quaternion.Euler(0, _body, 0) * f; }

        /// <summary>The mouse turned the view by so many degrees. Gives back the new view.</summary>
        public float Turn(float yaw, float by, bool held, bool walks, float dt)
        {
            See(yaw); yaw += by; if (held) { if (!_held) _way = _back ? _way : yaw - by; _back = false; yaw = _way + Mathf.Clamp(Mathf.DeltaAngle(_way, yaw), -End, End); }
            else
            {
                if (_held) _back = walks; if (_back) { /* let go while walking: the head comes back to the front */ _way += by; float off = Mathf.DeltaAngle(yaw, _way); _back = walks && Mathf.Abs(off) > .5f; yaw += _back ? off * (1 - Mathf.Exp(-dt * 12)) : walks ? off : 0; }
                if (!_back) _way = yaw;
            }
            _held = held; float d = Mathf.Abs(Mathf.DeltaAngle(_body, yaw)); _comes = !walks && !held && d > (_comes ? 15 : Free); // on the spot: once they come along they come nearly all the way
            if (walks || held || _comes) _body = Mathf.MoveTowardsAngle(_body, held || _back ? _way : yaw, (walks ? 380 : 150) * dt); d = Mathf.DeltaAngle(_body, yaw); if (Mathf.Abs(d) > End) _body = yaw - Mathf.Sign(d) * End; _last = yaw; return yaw;
        }
    }
}
