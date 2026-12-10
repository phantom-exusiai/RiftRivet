using UnityEngine;

namespace RiftRivet
{
    public partial class Expedition
    {
        int flightSequence;

        void FlyEnemy(Foe f, Vector3 targetPosition, float range, float dt)
        {
            var ship = f.model.transform;
            Vector3 offset = targetPosition - ship.position;
            float distance = offset.magnitude;
            Vector3 inward = distance > .001f ? offset / distance : ship.forward;
            Vector3 side = Vector3.Cross(Vector3.up, inward) * f.orbitSign;
            f.flightTime += dt;
            float wave = Mathf.Sin(f.flightTime * (f.kind == 1 ? .75f : .52f));
            float spacingRatio = f.kind switch { 1 => .83f, 2 => .48f, 3 => .74f, _ => .65f };
            float spacing = range * spacingRatio + wave * (f.kind == 0 ? 2 : 1);
            float radial = Mathf.Clamp((distance - spacing) / 4, -1, 1);
            float lateral = f.kind == 1 ? .85f * wave : .85f;
            // Distant ships close the gap before broadening their arcs.
            lateral *= Mathf.Lerp(1, .18f, Mathf.InverseLerp(range, range + 8, distance));
            Vector3 course = inward * radial + side * lateral;
            foreach (var other in foes)
            {
                if (other == f) continue;
                Vector3 away = ship.position - other.model.transform.position;
                float gap = away.magnitude;
                float clearance = f.kind == 3 || other.kind == 3 ? 4.4f : 2.9f;
                if (gap < clearance)
                    course += (gap > .01f ? away / gap : side) * (1 - gap / clearance) * 1.7f;
            }
            // Bend paths back toward the playable area near the sector edge.
            course -= ship.position.normalized * Mathf.InverseLerp(42, 49, ship.position.magnitude) * 1.6f;
            float speed = f.kind switch { 1 => 3.6f, 2 => 6.8f, 3 => f.phase ? 3.6f : 2.6f, _ => 4.5f };
            speed *= FlightSpeedFactor(f);
            if (f.warning) speed *= f.kind == 2 ? .52f : .78f;
            Vector3 desired = Vector3.ClampMagnitude(course, 1) * speed;
            f.flightVelocity = Vector3.MoveTowards(f.flightVelocity, desired, (f.kind == 3 ? 6 : 13) * dt);
            ship.position += f.flightVelocity * dt;
            Vector3 heading = f.warning ? f.aim - ship.position : f.flightVelocity;
            TurnEnemy(ship, heading, (f.kind == 3 ? 80 : 175) * dt);
        }

        float FlightSpeedFactor(Foe f) =>
            region.movement * (f.slow > 0 ? .7f : 1) * (1 + .1f * (depth - 1));

        static void TurnEnemy(Transform ship, Vector3 heading, float degrees)
        {
            if (heading.sqrMagnitude > .001f)
                ship.rotation = Quaternion.RotateTowards(ship.rotation, Quaternion.LookRotation(heading), degrees);
        }

        static Vector3 PassDirection(Foe f)
        {
            Vector3 offset = f.aim - f.model.transform.position;
            return offset.sqrMagnitude > .001f ? offset.normalized : f.model.transform.forward;
        }

        void BeginPass(Foe f)
        {
            f.passDirection = PassDirection(f);
            f.passRemaining = Vector3.Distance(f.model.transform.position, f.aim) + 3;
            f.lastPlayerPosition = Player.transform.position;
            f.passHit = false;
        }

        void AdvancePass(Foe f, float dt)
        {
            var ship = f.model.transform;
            Vector3 start = ship.position;
            float speed = 16 * FlightSpeedFactor(f);
            float travel = Mathf.Min(f.passRemaining, speed * dt);
            ship.position += f.passDirection * travel;
            TurnEnemy(ship, f.passDirection, 300 * dt);
            f.passRemaining -= travel;
            f.flightVelocity = f.passDirection * speed;

            // Sweep both moving centres over this tick so a short crossing cannot skip contact.
            Vector3 relativeStart = start - f.lastPlayerPosition;
            Vector3 relativeStep = ship.position - Player.transform.position - relativeStart;
            float contact = relativeStep.sqrMagnitude > .000001f
                ? Mathf.Clamp01(-Vector3.Dot(relativeStart, relativeStep) / relativeStep.sqrMagnitude) : 0;
            if (!f.passHit && (relativeStart + relativeStep * contact).sqrMagnitude < 1.8f * 1.8f)
            {
                f.passHit = true;
                Incoming(f, EnemyDamage(f));
            }
            f.lastPlayerPosition = Player.transform.position;
        }

        float EnemyDamage(Foe f) => (f.kind == 3 ? 20 : 10) * region.damage *
            (f.elite ? 1.3f : 1) * (1 + .35f * (depth - 1));
    }
}
