using System.Collections.Generic;
using UnityEngine;

public partial class CampusWorld
{
    readonly List<Rect> walkObstacles = new List<Rect>();
    const float WalkClearance = 0.62f;
    readonly List<Vector2> walkCorners = new List<Vector2>();
    float[,] walkLinks;
    Vector2 guideGoal;
    Vector2 guideCorner;
    bool hasGuideCorner;

    void BuildWalkGuides()
    {
        foreach (var block in buildingRects)
            AddWalkObstacle(block);
        foreach (var median in streetMedianRects)
            AddWalkObstacle(median);
        foreach (var shore in lakeOutlines)
        {
            var min = new Vector2(shore[0].x, shore[0].z);
            var max = min;
            foreach (var point in shore)
            {
                var position = new Vector2(point.x, point.z);
                min = Vector2.Min(min, position);
                max = Vector2.Max(max, position);
            }
            AddWalkObstacle(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
        }

        AddWalkObstacle(new Rect(-7.6f, FountainPosition.z - 7.6f, 15.2f, 15.2f));
        AddWalkObstacle(new Rect(GateFlowerBedPosition.x - GateIslandHalfWidth, GateFlowerBedPosition.z - GateIslandHalfDepth,
            GateIslandHalfWidth * 2f, GateIslandHalfDepth * 2f));
        AddWalkObstacle(new Rect(GateGuardhousePosition.x - GateGuardhouseWidth * 0.5f, GateGuardhousePosition.z - GateGuardhouseDepth * 0.5f,
            GateGuardhouseWidth, GateGuardhouseDepth));
        foreach (var fence in gateFenceFootprints)
            AddWalkObstacle(fence);
        foreach (float side in new[] { -1f, 1f })
        {
            AddWalkObstacle(new Rect(side * BridgeParapetX - BridgeParapetWidth * 0.5f, MainGateZ,
                BridgeParapetWidth, BridgeLength));
            AddWalkObstacle(new Rect(side * GatePillarX - GatePillarBaseWidth * 0.5f, MainGateZ - GatePillarBaseDepth * 0.5f,
                GatePillarBaseWidth, GatePillarBaseDepth));
        }

        // Building corners form a reusable visibility graph. Add only exposed corners that can be walked around.
        const float gap = 0.24f;
        foreach (var obstacle in walkObstacles)
        {
            AddWalkCorner(new Vector2(obstacle.xMin - gap, obstacle.yMin - gap));
            AddWalkCorner(new Vector2(obstacle.xMin - gap, obstacle.yMax + gap));
            AddWalkCorner(new Vector2(obstacle.xMax + gap, obstacle.yMin - gap));
            AddWalkCorner(new Vector2(obstacle.xMax + gap, obstacle.yMax + gap));
        }

        int count = walkCorners.Count;
        walkLinks = new float[count, count];
        for (int i = 0; i < count; i++)
        for (int j = i + 1; j < count; j++)
        {
            if (CanWalkStraight(walkCorners[i], walkCorners[j]))
                walkLinks[i, j] = walkLinks[j, i] = Vector2.Distance(walkCorners[i], walkCorners[j]);
        }
    }

    void AddWalkObstacle(Rect rect)
    {
        walkObstacles.Add(Rect.MinMaxRect(rect.xMin - WalkClearance, rect.yMin - WalkClearance,
            rect.xMax + WalkClearance, rect.yMax + WalkClearance));
    }

    void AddWalkCorner(Vector2 point)
    {
        if (!MapBounds.Contains(point)) return;
        foreach (var obstacle in walkObstacles)
            if (obstacle.Contains(point)) return;
        walkCorners.Add(point);
    }

    public Vector3 GuidePoint(Vector3 position, Vector3 destination)
    {
        var from = new Vector2(position.x, position.z);
        var to = new Vector2(destination.x, destination.z);
        if (CanWalkStraight(from, to))
        {
            hasGuideCorner = false;
            return destination;
        }

        if (!hasGuideCorner || guideGoal != to || (guideCorner - from).sqrMagnitude < 0.36f || !CanWalkStraight(from, guideCorner))
        {
            guideGoal = to;
            hasGuideCorner = TryFindWalkCorner(from, to, out guideCorner);
        }
        return hasGuideCorner ? new Vector3(guideCorner.x, 0f, guideCorner.y) : destination;
    }

    bool TryFindWalkCorner(Vector2 from, Vector2 to, out Vector2 corner)
    {
        int count = walkCorners.Count;
        var distances = new float[count];
        var firstHop = new int[count];
        var visited = new bool[count];
        for (int i = 0; i < count; i++)
        {
            firstHop[i] = i;
            distances[i] = CanWalkStraight(from, walkCorners[i])
                ? Vector2.Distance(from, walkCorners[i]) : float.PositiveInfinity;
        }

        float bestDistance = float.PositiveInfinity;
        int bestHop = -1;
        for (int step = 0; step < count; step++)
        {
            int next = -1;
            float distance = bestDistance;
            for (int i = 0; i < count; i++)
            {
                if (visited[i] || distances[i] >= distance) continue;
                distance = distances[i];
                next = i;
            }
            if (next == -1) break;
            visited[next] = true;

            float finish = distance + Vector2.Distance(walkCorners[next], to);
            if (finish < bestDistance && CanWalkStraight(walkCorners[next], to))
            {
                bestDistance = finish;
                bestHop = firstHop[next];
            }

            for (int i = 0; i < count; i++)
            {
                float edge = walkLinks[next, i];
                if (visited[i] || edge == 0f || distance + edge >= distances[i]) continue;
                distances[i] = distance + edge;
                firstHop[i] = firstHop[next];
            }
        }

        corner = bestHop < 0 ? to : walkCorners[bestHop];
        return bestHop >= 0;
    }

    bool CanWalkStraight(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        foreach (var padded in walkObstacles)
        {
            // Entrances and players can sit in a clearance margin. Use the actual footprint at either endpoint.
            Rect obstacle = padded;
            if (padded.Contains(from) || padded.Contains(to))
            {
                obstacle = Rect.MinMaxRect(padded.xMin + WalkClearance, padded.yMin + WalkClearance,
                    padded.xMax - WalkClearance, padded.yMax - WalkClearance);
                if (obstacle.Contains(from)) continue;
            }
            float enter = 0f;
            float leave = 1f;
            if (ClipWalkAxis(from.x, delta.x, obstacle.xMin, obstacle.xMax, ref enter, ref leave) &&
                ClipWalkAxis(from.y, delta.y, obstacle.yMin, obstacle.yMax, ref enter, ref leave))
                return false;
        }
        return true;
    }

    static bool ClipWalkAxis(float origin, float delta, float min, float max, ref float enter, ref float leave)
    {
        if (Mathf.Abs(delta) < 0.0001f) return origin >= min && origin <= max;
        float a = (min - origin) / delta;
        float b = (max - origin) / delta;
        enter = Mathf.Max(enter, Mathf.Min(a, b));
        leave = Mathf.Min(leave, Mathf.Max(a, b));
        return enter <= leave;
    }
}
