using System;
using System.Collections.Generic;
using TowerDefense.Base;
using TowerDefense.Combat;
using TowerDefense.Enemies;
using TowerDefense.Grid;
using TowerDefense.Nests;
using TowerDefense.Player;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>스킬이 겨눈 것. 지점이거나 설치물이다.</summary>
    public struct SkillTarget
    {
        public Vector3 Point;
        public Structure Structure;
    }

    /// <summary>스킬이 맵에 작용할 때 쓰는 것들과, 시선으로 대상을 고르는 방법.</summary>
    public class SkillContext
    {
        // 설치물의 가운데 높이와, 시선이 이만큼 가까이 지나면 겨눈 것으로 본다
        private const float StructureHeight = 1f;
        private const float StructureRadius = 1.3f;

        private static readonly RaycastHit[] hits = new RaycastHit[64];

        public SkillContext(Transform body, PlayerView view, CharacterController controller, PlayerMana mana,
            BuildGrid grid, StructureRegistry registry, BaseStarter starter, NestSystem nests)
        {
            Body = body;
            View = view;
            Controller = controller;
            Mana = mana;
            Grid = grid;
            Registry = registry;
            Starter = starter;
            Nests = nests;
        }

        public Transform Body { get; }
        public PlayerView View { get; }
        public CharacterController Controller { get; }
        public PlayerMana Mana { get; }
        public BuildGrid Grid { get; }
        public StructureRegistry Registry { get; }
        public BaseStarter Starter { get; }
        public NestSystem Nests { get; }

        /// <summary>지점에서 수평 거리 radius 안에 자리가 걸친 둥지.</summary>
        public List<Nest> GetNests(Vector3 point, float radius)
        {
            var found = new List<Nest>();
            foreach (Nest nest in Nests.Nests)
            {
                if (nest.IsAlive && nest.DistanceTo(Grid, point) <= radius) found.Add(nest);
            }
            return found;
        }

        /// <summary>
        /// 시선이 닿는 바닥의 지점. 먼저 부딪히는 것의 발밑이며, 아무것도 없으면 range만큼 앞이다.
        /// 플레이어에게서 수평으로 range보다 멀지 않다.
        /// </summary>
        public Vector3 AimGround(float range)
        {
            float ground = Grid.transform.position.y;
            Ray ray = View.AimRay;
            float nearest = float.MaxValue;
            int count = Physics.RaycastNonAlloc(ray, hits, range * 2f, Physics.AllLayers,
                QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.transform.IsChildOf(Body)) continue;
                // 감지용 영역 중에서는 적의 것만 본다
                if (hits[i].collider.isTrigger && hits[i].collider.GetComponentInParent<Enemy>() == null) continue;

                nearest = Mathf.Min(nearest, hits[i].distance);
            }
            if (new Plane(Vector3.up, Grid.transform.position).Raycast(ray, out float distance))
            {
                nearest = Mathf.Min(nearest, distance);
            }
            Vector3 point = nearest < float.MaxValue ? ray.GetPoint(nearest) : ray.GetPoint(range);

            Vector3 offset = point - Body.position;
            offset.y = 0f;
            point = Body.position + Vector3.ClampMagnitude(offset, range);
            point.y = ground;
            return point;
        }

        /// <summary>시선에 가장 가까이 걸리는 설치물을 고른다. 앞에 있는 것이 먼저다.</summary>
        public bool TryAimStructure(float range, Func<Structure, bool> accepts, out Structure result)
        {
            result = null;
            float best = float.MaxValue;
            Ray aim = View.AimRay;
            Vector3 origin = aim.origin;
            Vector3 direction = aim.direction;
            foreach (Structure structure in Registry.Placed)
            {
                if (structure == null || !accepts(structure)) continue;

                Vector3 center = structure.transform.position + Vector3.up * StructureHeight;
                float along = Vector3.Dot(center - origin, direction);
                if (along < 0f || along > range) continue;

                float aside = Vector3.Distance(center, origin + direction * along);
                if (aside > StructureRadius) continue;

                float score = along + aside * 2f;
                if (score >= best) continue;

                best = score;
                result = structure;
            }
            return result != null;
        }

        /// <summary>지점에서 수평 거리 radius 안에 몸이 걸친 살아 있는 적. 비행하는 적도 포함한다.</summary>
        public static List<Enemy> GetEnemies(Vector3 point, float radius)
        {
            var found = new List<Enemy>();
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive) continue;

                Vector3 offset = enemy.transform.position - point;
                offset.y = 0f;
                float reach = radius + enemy.BodyRadius;
                if (offset.sqrMagnitude <= reach * reach) found.Add(enemy);
            }
            return found;
        }

        /// <summary>범위를 잠깐 보여준다.</summary>
        public static void Flash(AreaFlash prefab, Vector3 point, float radius)
        {
            if (prefab != null) UnityEngine.Object.Instantiate(prefab, point, Quaternion.identity).Show(radius);
        }
    }
}
