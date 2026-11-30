using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TowerDefense.Data;
using TowerDefense.Economy;
using UnityEngine;

namespace TowerDefense.Saving
{
    /// <summary>
    /// 저장한 이름으로 데이터 에셋을 찾는다. 씬이 쓰는 데이터(맵, 진행, 설치 목록, 스킬)에서 시작해 직렬화 필드를
    /// 따라가며 닿는 GameData를 모두 모은다. 데이터가 늘어도 여기는 고치지 않는다.
    /// </summary>
    public class DataCatalog
    {
        private readonly Dictionary<string, List<GameData>> byName = new Dictionary<string, List<GameData>>();
        private readonly HashSet<object> visited = new HashSet<object>();

        /// <summary>그 데이터에서 닿는 데이터를 더한다.</summary>
        public void Add(GameData root)
        {
            Visit(root);
        }

        /// <summary>그 이름의 데이터. 없으면 null.</summary>
        public T Find<T>(string name) where T : GameData
        {
            if (string.IsNullOrEmpty(name) || !byName.TryGetValue(name, out List<GameData> found)) return null;

            foreach (GameData data in found)
            {
                if (data is T typed) return typed;
            }
            return null;
        }

        /// <summary>저장한 수량 목록을 되돌린다. 없는 자원은 뺀다.</summary>
        public List<ResourceAmount> ToAmounts(IEnumerable<Amount> amounts)
        {
            var result = new List<ResourceAmount>();
            foreach (Amount item in amounts)
            {
                ResourceDefinition resource = Find<ResourceDefinition>(item.resource);
                if (resource != null) result.Add(new ResourceAmount(resource, item.amount));
            }
            return result;
        }

        /// <summary>수량 목록을 저장하는 모양으로 바꾼다.</summary>
        public static List<Amount> FromAmounts(IEnumerable<ResourceAmount> amounts)
        {
            var result = new List<Amount>();
            foreach (ResourceAmount item in amounts)
            {
                if (item.resource != null) result.Add(new Amount { resource = item.resource.name, amount = item.amount });
            }
            return result;
        }

        private void Visit(object value)
        {
            if (value == null) return;

            if (value is UnityEngine.Object unity)
            {
                // 모형이나 머티리얼은 따라가지 않는다
                if (!(unity is GameData data) || data == null || !visited.Add(data)) return;

                if (!byName.TryGetValue(data.name, out List<GameData> same))
                {
                    same = new List<GameData>();
                    byName.Add(data.name, same);
                }
                foreach (GameData other in same)
                {
                    if (other.GetType() == data.GetType())
                    {
                        Debug.LogWarning($"[저장] 이름이 같은 데이터가 있습니다: {data.name}", data);
                    }
                }
                same.Add(data);
                VisitFields(data);
                return;
            }

            Type type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is string) return;

            if (value is IEnumerable items)
            {
                foreach (object item in items) Visit(item);
                return;
            }
            // 데이터 안에 묶어 둔 항목(묶음, 해금 목록 등)
            if (type.IsSerializable) VisitFields(value);
        }

        private void VisitFields(object owner)
        {
            for (Type type = owner.GetType();
                 type != null && type != typeof(ScriptableObject) && type != typeof(object);
                 type = type.BaseType)
            {
                FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public
                                                    | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                foreach (FieldInfo field in fields)
                {
                    if (field.IsPublic || field.IsDefined(typeof(SerializeField), false)) Visit(field.GetValue(owner));
                }
            }
        }
    }
}
