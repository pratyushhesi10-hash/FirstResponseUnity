using System;
using UnityEngine;

namespace FirstResponse.Workshop
{
    public enum Supply { Wipe, Swab, Dressing }
    public enum Gesture { Moving, Contact, Lift, PatAgain, Ready, Applied }

    // Input-independent exercise checks in metres and seconds, relative to the insert.
    // These are simulator tolerances. No force or clinical outcome is inferred.
    public sealed class CareSequence
    {
        public int Completed { get; private set; }
        public Supply Required => (Supply)Math.Min(Completed, 2);
        public Gesture State { get; private set; }
        public int Rejections { get; private set; }
        public float Swipe { get; private set; }
        public float Dwell { get; private set; }
        float firstX;
        bool armed, crossed, lifted;

        public void ResetMotion()
        {
            State = Gesture.Moving;
            Swipe = Dwell = 0;
            armed = crossed = lifted = false;
        }

        public void Restock()
        {
            Completed = 0;
            ResetMotion();
        }

        public void Reject()
        {
            Rejections++;
            ResetMotion();
        }

        // Require the whole visible mark inside the 36 x 35 mm absorbent centre.
        static bool CoversMark(Vector3 tip, Quaternion tool)
        {
            var inverse = Quaternion.Inverse(tool);
            for (int i=0; i<4; i++)
            {
                var corner = new Vector3((i&1)==0 ? -.012f : .012f, 0, i<2 ? -.005f : .005f);
                Vector3 p = inverse * (corner - tip);
                if (Mathf.Abs(p.x) > .018f || Mathf.Abs(p.z) > .0175f || Mathf.Abs(p.y) > .014f)
                    return false;
            }
            return true;
        }

        public void Sample(Vector3 local, Quaternion tool, float seconds)
        {
            if (Completed == 3 || State == Gesture.Applied) return;
            bool flat = Vector3.Dot(tool*Vector3.up, Vector3.up) > .79f;
            bool contact = flat && Mathf.Abs(local.z) <= .018f && local.y >= -.009f && local.y <= .014f;
            float x = Mathf.Abs(local.x);
            if (Required == Supply.Swab && State == Gesture.Lift)
            {
                if (flat && x < .04f && Mathf.Abs(local.z) < .04f && local.y > .034f)
                {
                    lifted = true;
                    Dwell = 0;
                    State = Gesture.PatAgain;
                }
                return;
            }
            if (!contact || x > (Required == Supply.Wipe ? .048f : .016f) ||
                (Required == Supply.Dressing && !CoversMark(local,tool)))
            {
                State = lifted ? Gesture.PatAgain : Gesture.Moving;
                Dwell = Swipe = 0;
                armed = crossed = false;
                return;
            }
            if (State != Gesture.Contact && State != Gesture.Ready) firstX = local.x;
            State = Gesture.Contact;
            Dwell += Mathf.Clamp(seconds, 0, .05f);
            switch (Required)
            {
                case Supply.Wipe:
                    if (!armed && x >= .019f)
                    {
                        firstX = local.x;
                        armed = true;
                        Dwell = 0;
                    }
                    if (armed && x < .009f) crossed = true;
                    Swipe = Mathf.Abs(local.x - firstX);
                    if (crossed && Swipe >= .042f && firstX * local.x < 0 && Dwell >= .14f)
                        State = Gesture.Applied;
                    break;
                case Supply.Swab:
                    if (Dwell >= .15f) State = lifted ? Gesture.Applied : Gesture.Lift;
                    break;
                case Supply.Dressing:
                    if (Dwell >= .65f) State = Gesture.Ready;
                    break;
            }
        }

        public bool Accept(Supply item, bool released)
        {
            if (Completed == 3 || item != Required) return false;
            if (item == Supply.Dressing ? !released || State != Gesture.Ready : State != Gesture.Applied) return false;
            Completed++;
            ResetMotion();
            return true;
        }
    }
}
