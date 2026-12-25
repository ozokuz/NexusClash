// Ported from RVO2 Library 2.0.3 (Agent.cc), Copyright 2008 University of North Carolina at Chapel
// Hill, licensed under the Apache License, Version 2.0: https://www.apache.org/licenses/LICENSE-2.0
// Changes: per-wall clearance, open wall ends, uneven agent responsibility, scalar float maths.

using System.Collections.Generic;

namespace NexusClash.Simulation.Movement;

/// <summary>
/// A ground-plane vector for <see cref="Orca"/>, with each operator done as scalar float steps in a
/// fixed order (see <see cref="SimMath"/>), so the solver never goes through hardware vector maths.
/// </summary>
internal readonly record struct OrcaVector(float X, float Y)
{
    public static readonly OrcaVector Zero = new(0f, 0f);

    public static OrcaVector operator +(OrcaVector a, OrcaVector b) => new(a.X + b.X, a.Y + b.Y);

    public static OrcaVector operator -(OrcaVector a, OrcaVector b) => new(a.X - b.X, a.Y - b.Y);

    public static OrcaVector operator -(OrcaVector a) => new(-a.X, -a.Y);

    public static OrcaVector operator *(float s, OrcaVector v) => new(s * v.X, s * v.Y);

    public static OrcaVector operator /(OrcaVector v, float s) => new(v.X / s, v.Y / s);

    /// <summary>The dot product.</summary>
    public static float operator *(OrcaVector a, OrcaVector b) => a.X * b.X + a.Y * b.Y;

    public float LengthSquared => X * X + Y * Y;

    /// <summary>The 2D cross product: positive when <paramref name="b"/> turns left of <paramref name="a"/>.</summary>
    public static float Det(OrcaVector a, OrcaVector b) => a.X * b.Y - a.Y * b.X;

    /// <summary>Scaled to length 1, or zero when it has no length.</summary>
    public OrcaVector Normalized()
    {
        float lengthSquared = LengthSquared;
        return lengthSquared == 0f ? this : this / SimMath.Sqrt(lengthSquared);
    }
}

/// <summary>A half-plane of allowed velocities: those on the left of <see cref="Direction"/> through <see cref="Point"/>.</summary>
internal readonly record struct OrcaLine(OrcaVector Point, OrcaVector Direction);

/// <summary>
/// One wall as an agent sees it, with its neighbours along the boundary it belongs to: the
/// walkable side is on the right going from <see cref="Start"/> to <see cref="End"/>.
/// </summary>
internal readonly record struct OrcaWall(
    OrcaVector Start,
    OrcaVector End,
    OrcaVector Direction,
    bool StartConvex,
    bool EndConvex,
    bool HasPrevious,
    OrcaVector PreviousDirection,
    bool HasNext,
    OrcaVector NextDirection);

/// <summary>
/// Optimal reciprocal collision avoidance (ORCA), after RVO2's <c>Agent::computeNewVelocity</c> and
/// <c>linearProgram1-3</c>: constraints from walls and neighbouring agents, then the allowed
/// velocity closest to the preferred one.
/// </summary>
internal static class Orca
{
    private const float Epsilon = 0.00001f;

    /// <summary>
    /// Adds the constraint that keeps an agent at <paramref name="position"/>, <paramref name="clearance"/>
    /// in radius, from reaching <paramref name="wall"/> within the time <paramref name="invTimeHorizon"/>
    /// is the inverse of. Nothing is added when walls already added cover it.
    /// </summary>
    public static void AddWallLine(List<OrcaLine> lines, OrcaWall wall, OrcaVector position, OrcaVector velocity, float clearance, float invTimeHorizon)
    {
        // RVO2's two obstacle vertices, each with its own point, convexity and the directions of the
        // walls leaving it (unitDir_) and arriving at it (the previous vertex's unitDir_).
        OrcaVector point1 = wall.Start;
        bool convex1 = wall.StartConvex;
        bool hasIn1 = wall.HasPrevious;
        OrcaVector in1 = wall.PreviousDirection;
        OrcaVector out1 = wall.Direction;
        OrcaVector point2 = wall.End;
        bool convex2 = wall.EndConvex;
        bool hasOut2 = wall.HasNext;
        OrcaVector out2 = wall.NextDirection;

        OrcaVector relativePosition1 = point1 - position;
        OrcaVector relativePosition2 = point2 - position;

        foreach (OrcaLine existing in lines)
        {
            if (OrcaVector.Det((invTimeHorizon * relativePosition1) - existing.Point, existing.Direction) - (invTimeHorizon * clearance) >= -Epsilon
                && OrcaVector.Det((invTimeHorizon * relativePosition2) - existing.Point, existing.Direction) - (invTimeHorizon * clearance) >= -Epsilon)
            {
                return;
            }
        }

        float distSq1 = relativePosition1.LengthSquared;
        float distSq2 = relativePosition2.LengthSquared;
        float radiusSq = clearance * clearance;
        OrcaVector wallVector = point2 - point1;
        float s = ((-relativePosition1) * wallVector) / wallVector.LengthSquared;
        float distSqLine = ((-relativePosition1) - (s * wallVector)).LengthSquared;

        if (s < 0f && distSq1 <= radiusSq)
        {
            // Touching the start vertex.
            if (convex1)
            {
                lines.Add(new OrcaLine(OrcaVector.Zero, new OrcaVector(-relativePosition1.Y, relativePosition1.X).Normalized()));
            }

            return;
        }

        if (s > 1f && distSq2 <= radiusSq)
        {
            // Touching the end vertex: left to the next wall when that one faces the agent.
            if (convex2 && (!hasOut2 || OrcaVector.Det(relativePosition2, out2) >= 0f))
            {
                lines.Add(new OrcaLine(OrcaVector.Zero, new OrcaVector(-relativePosition2.Y, relativePosition2.X).Normalized()));
            }

            return;
        }

        if (s >= 0f && s <= 1f && distSqLine <= radiusSq)
        {
            // Touching the wall itself.
            lines.Add(new OrcaLine(OrcaVector.Zero, -out1));
            return;
        }

        // No contact: the velocity obstacle's legs. Seen obliquely, both come from one vertex.
        OrcaVector leftLegDirection;
        OrcaVector rightLegDirection;
        bool oneVertex = false;
        if (s < 0f && distSqLine <= radiusSq)
        {
            if (!convex1)
            {
                return;
            }

            point2 = point1;
            convex2 = convex1;
            hasOut2 = true;
            out2 = out1;
            oneVertex = true;
            float leg1 = LegLength(distSq1, radiusSq);
            leftLegDirection = LeftLeg(relativePosition1, leg1, clearance, distSq1);
            rightLegDirection = RightLeg(relativePosition1, leg1, clearance, distSq1);
        }
        else if (s > 1f && distSqLine <= radiusSq)
        {
            if (!convex2)
            {
                return;
            }

            point1 = point2;
            convex1 = convex2;
            hasIn1 = true;
            in1 = out1;
            out1 = hasOut2 ? out2 : out1;
            oneVertex = true;
            float leg2 = LegLength(distSq2, radiusSq);
            leftLegDirection = LeftLeg(relativePosition2, leg2, clearance, distSq2);
            rightLegDirection = RightLeg(relativePosition2, leg2, clearance, distSq2);
        }
        else
        {
            leftLegDirection = convex1
                ? LeftLeg(relativePosition1, LegLength(distSq1, radiusSq), clearance, distSq1)
                : -out1;
            rightLegDirection = convex2
                ? RightLeg(relativePosition2, LegLength(distSq2, radiusSq), clearance, distSq2)
                : out1;
        }

        // A leg can't point into the neighbouring wall at a convex vertex: that wall's cut-off line
        // takes over, and a velocity projected on such a "foreign" leg adds no constraint.
        bool isLeftLegForeign = false;
        bool isRightLegForeign = false;
        if (convex1 && hasIn1 && OrcaVector.Det(leftLegDirection, -in1) >= 0f)
        {
            leftLegDirection = -in1;
            isLeftLegForeign = true;
        }

        if (convex2 && hasOut2 && OrcaVector.Det(rightLegDirection, out2) <= 0f)
        {
            rightLegDirection = out2;
            isRightLegForeign = true;
        }

        OrcaVector leftCutoff = invTimeHorizon * (point1 - position);
        OrcaVector rightCutoff = invTimeHorizon * (point2 - position);
        OrcaVector cutoffVector = rightCutoff - leftCutoff;

        float t = oneVertex ? 0.5f : ((velocity - leftCutoff) * cutoffVector) / cutoffVector.LengthSquared;
        float tLeft = (velocity - leftCutoff) * leftLegDirection;
        float tRight = (velocity - rightCutoff) * rightLegDirection;

        if ((t < 0f && tLeft < 0f) || (oneVertex && tLeft < 0f && tRight < 0f))
        {
            OrcaVector unitW = (velocity - leftCutoff).Normalized();
            lines.Add(new OrcaLine(leftCutoff + (clearance * invTimeHorizon * unitW), new OrcaVector(unitW.Y, -unitW.X)));
            return;
        }

        if (t > 1f && tRight < 0f)
        {
            OrcaVector unitW = (velocity - rightCutoff).Normalized();
            lines.Add(new OrcaLine(rightCutoff + (clearance * invTimeHorizon * unitW), new OrcaVector(unitW.Y, -unitW.X)));
            return;
        }

        float distSqCutoff = t < 0f || t > 1f || oneVertex ? float.PositiveInfinity : (velocity - (leftCutoff + (t * cutoffVector))).LengthSquared;
        float distSqLeft = tLeft < 0f ? float.PositiveInfinity : (velocity - (leftCutoff + (tLeft * leftLegDirection))).LengthSquared;
        float distSqRight = tRight < 0f ? float.PositiveInfinity : (velocity - (rightCutoff + (tRight * rightLegDirection))).LengthSquared;

        if (distSqCutoff <= distSqLeft && distSqCutoff <= distSqRight)
        {
            OrcaVector direction = -out1;
            lines.Add(new OrcaLine(leftCutoff + (clearance * invTimeHorizon * new OrcaVector(-direction.Y, direction.X)), direction));
            return;
        }

        if (distSqLeft <= distSqRight)
        {
            if (!isLeftLegForeign)
            {
                lines.Add(new OrcaLine(leftCutoff + (clearance * invTimeHorizon * new OrcaVector(-leftLegDirection.Y, leftLegDirection.X)), leftLegDirection));
            }

            return;
        }

        if (!isRightLegForeign)
        {
            OrcaVector direction = -rightLegDirection;
            lines.Add(new OrcaLine(rightCutoff + (clearance * invTimeHorizon * new OrcaVector(-direction.Y, direction.X)), direction));
        }
    }

    /// <summary>
    /// The constraint that keeps two agents apart for the time <paramref name="invTimeHorizon"/> is
    /// the inverse of, with <paramref name="share"/> of the avoidance falling on the first (RVO2 splits it evenly).
    /// </summary>
    public static OrcaLine AgentLine(
        OrcaVector relativePosition,
        OrcaVector velocity,
        OrcaVector otherVelocity,
        float combinedRadius,
        float invTimeHorizon,
        float invTimeStep,
        float share)
    {
        OrcaVector relativeVelocity = velocity - otherVelocity;
        float distSq = relativePosition.LengthSquared;
        float combinedRadiusSq = combinedRadius * combinedRadius;
        OrcaVector direction;
        OrcaVector u;

        if (distSq > combinedRadiusSq)
        {
            OrcaVector w = relativeVelocity - (invTimeHorizon * relativePosition);
            float wLengthSq = w.LengthSquared;
            float dotProduct1 = w * relativePosition;

            if (dotProduct1 < 0f && dotProduct1 * dotProduct1 > combinedRadiusSq * wLengthSq)
            {
                // Project on the cut-off circle.
                float wLength = SimMath.Sqrt(wLengthSq);
                OrcaVector unitW = w / wLength;
                direction = new OrcaVector(unitW.Y, -unitW.X);
                u = ((combinedRadius * invTimeHorizon) - wLength) * unitW;
            }
            else
            {
                // Project on a leg.
                float leg = SimMath.Sqrt(distSq - combinedRadiusSq);
                direction = OrcaVector.Det(relativePosition, w) > 0f
                    ? LeftLeg(relativePosition, leg, combinedRadius, distSq)
                    : -RightLeg(relativePosition, leg, combinedRadius, distSq);
                float dotProduct2 = relativeVelocity * direction;
                u = (dotProduct2 * direction) - relativeVelocity;
            }
        }
        else
        {
            // Overlapping: get apart within this one tick.
            OrcaVector w = relativeVelocity - (invTimeStep * relativePosition);
            float wLength = SimMath.Sqrt(w.LengthSquared);
            OrcaVector unitW = wLength > 0f ? w / wLength : new OrcaVector(1f, 0f);
            direction = new OrcaVector(unitW.Y, -unitW.X);
            u = ((combinedRadius * invTimeStep) - wLength) * unitW;
        }

        return new OrcaLine(velocity + (share * u), direction);
    }

    /// <summary>
    /// The velocity closest to <paramref name="preferred"/> within <paramref name="maxSpeed"/> that
    /// satisfies every line; when none does, the one that breaks the agent lines least while still
    /// keeping the first <paramref name="wallLineCount"/> (the walls).
    /// </summary>
    public static OrcaVector Solve(List<OrcaLine> lines, List<OrcaLine> scratch, int wallLineCount, float maxSpeed, OrcaVector preferred)
    {
        int lineFail = LinearProgram2(lines, maxSpeed, preferred, false, out OrcaVector result);
        if (lineFail < lines.Count)
        {
            LinearProgram3(lines, scratch, wallLineCount, lineFail, maxSpeed, ref result);
        }

        return result;
    }

    /// <summary>How far away a leg touches the circle; 0 when rounding has the agent, right at its edge, just inside.</summary>
    private static float LegLength(float distSq, float radiusSq) => SimMath.Sqrt(SimMath.Max(distSq - radiusSq, 0f));

    private static OrcaVector LeftLeg(OrcaVector relativePosition, float leg, float radius, float distSq) =>
        new OrcaVector((relativePosition.X * leg) - (relativePosition.Y * radius), (relativePosition.X * radius) + (relativePosition.Y * leg)) / distSq;

    private static OrcaVector RightLeg(OrcaVector relativePosition, float leg, float radius, float distSq) =>
        new OrcaVector((relativePosition.X * leg) + (relativePosition.Y * radius), (-relativePosition.X * radius) + (relativePosition.Y * leg)) / distSq;

    private static bool LinearProgram1(List<OrcaLine> lines, int lineNo, float radius, OrcaVector optVelocity, bool directionOpt, ref OrcaVector result)
    {
        OrcaLine line = lines[lineNo];
        float dotProduct = line.Point * line.Direction;
        float discriminant = (dotProduct * dotProduct) + (radius * radius) - line.Point.LengthSquared;
        if (discriminant < 0f)
        {
            // The max-speed circle fully invalidates this line.
            return false;
        }

        float sqrtDiscriminant = SimMath.Sqrt(discriminant);
        float tLeft = -dotProduct - sqrtDiscriminant;
        float tRight = -dotProduct + sqrtDiscriminant;

        for (int i = 0; i < lineNo; i++)
        {
            float denominator = OrcaVector.Det(line.Direction, lines[i].Direction);
            float numerator = OrcaVector.Det(lines[i].Direction, line.Point - lines[i].Point);
            if (SimMath.Abs(denominator) <= Epsilon)
            {
                // (Almost) parallel.
                if (numerator < 0f)
                {
                    return false;
                }

                continue;
            }

            float t = numerator / denominator;
            if (denominator >= 0f)
            {
                tRight = SimMath.Min(tRight, t);
            }
            else
            {
                tLeft = SimMath.Max(tLeft, t);
            }

            if (tLeft > tRight)
            {
                return false;
            }
        }

        if (directionOpt)
        {
            result = optVelocity * line.Direction > 0f ? line.Point + (tRight * line.Direction) : line.Point + (tLeft * line.Direction);
        }
        else
        {
            float t = line.Direction * (optVelocity - line.Point);
            float clamped = t < tLeft ? tLeft : t > tRight ? tRight : t;
            result = line.Point + (clamped * line.Direction);
        }

        return true;
    }

    private static int LinearProgram2(List<OrcaLine> lines, float radius, OrcaVector optVelocity, bool directionOpt, out OrcaVector result)
    {
        if (directionOpt)
        {
            result = radius * optVelocity;
        }
        else if (optVelocity.LengthSquared > radius * radius)
        {
            result = radius * optVelocity.Normalized();
        }
        else
        {
            result = optVelocity;
        }

        for (int i = 0; i < lines.Count; i++)
        {
            if (OrcaVector.Det(lines[i].Direction, lines[i].Point - result) > 0f)
            {
                OrcaVector tempResult = result;
                if (!LinearProgram1(lines, i, radius, optVelocity, directionOpt, ref result))
                {
                    result = tempResult;
                    return i;
                }
            }
        }

        return lines.Count;
    }

    private static void LinearProgram3(List<OrcaLine> lines, List<OrcaLine> projLines, int wallLineCount, int beginLine, float radius, ref OrcaVector result)
    {
        float distance = 0f;
        for (int i = beginLine; i < lines.Count; i++)
        {
            if (OrcaVector.Det(lines[i].Direction, lines[i].Point - result) <= distance)
            {
                continue;
            }

            projLines.Clear();
            for (int k = 0; k < wallLineCount; k++)
            {
                projLines.Add(lines[k]);
            }

            for (int j = wallLineCount; j < i; j++)
            {
                OrcaVector point;
                float determinant = OrcaVector.Det(lines[i].Direction, lines[j].Direction);
                if (SimMath.Abs(determinant) <= Epsilon)
                {
                    if (lines[i].Direction * lines[j].Direction > 0f)
                    {
                        // Parallel, pointing the same way.
                        continue;
                    }

                    point = 0.5f * (lines[i].Point + lines[j].Point);
                }
                else
                {
                    point = lines[i].Point + ((OrcaVector.Det(lines[j].Direction, lines[i].Point - lines[j].Point) / determinant) * lines[i].Direction);
                }

                projLines.Add(new OrcaLine(point, (lines[j].Direction - lines[i].Direction).Normalized()));
            }

            OrcaVector tempResult = result;
            if (LinearProgram2(projLines, radius, new OrcaVector(-lines[i].Direction.Y, lines[i].Direction.X), true, out result) < projLines.Count)
            {
                // Only floating-point error gets here: keep the result as it was.
                result = tempResult;
            }

            distance = OrcaVector.Det(lines[i].Direction, lines[i].Point - result);
        }
    }
}
