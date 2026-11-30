using TowerDefense.Saving;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Buildings
{
    /// <summary>
    /// 설치된 건물. 1레벨로 지어지고, StructureBuilder를 통해 비용을 내고 레벨을 올리거나 부착물을 붙인다.
    /// </summary>
    public class Building : Structure
    {
        [Tooltip("레벨에 따라 머티리얼을 바꿀 모형. 비우면 바꾸지 않는다")]
        [SerializeField] private Renderer levelRenderer;
        [Tooltip("1레벨부터 순서대로")]
        [SerializeField] private Material[] levelMaterials = new Material[0];

        private int level = 1;

        public new BuildingDefinition Definition => base.Definition as BuildingDefinition;
        public override int Level => level;
        public bool IsMaxLevel => Definition == null || level >= Definition.MaxLevel;
        /// <summary>붙인 부착물. 없으면 null.</summary>
        public AttachmentDefinition Attachment { get; private set; }

        /// <summary>레벨을 올린다. 최대 체력이 늘어도 다친 비율은 그대로다.</summary>
        public void RaiseLevel()
        {
            if (IsMaxLevel) return;

            level++;
            Health.Resize(Definition.GetMaxHealth(level));
            if (levelRenderer != null && level <= levelMaterials.Length)
            {
                levelRenderer.sharedMaterial = levelMaterials[level - 1];
            }
        }

        /// <summary>부착물을 붙인다. 이미 붙어 있으면 바꾸지 않는다.</summary>
        public void Attach(AttachmentDefinition attachment)
        {
            if (Attachment != null || attachment == null) return;

            Attachment = attachment;
            if (attachment.Visual != null) Instantiate(attachment.Visual, transform);
        }

        public override void Capture(StructureState state)
        {
            base.Capture(state);
            state.attachment = Attachment != null ? Attachment.name : "";
        }

        public override void Restore(StructureState state, DataCatalog catalog)
        {
            // 레벨이 최대 체력을 정하므로 체력보다 먼저 올린다
            while (Level < state.level && !IsMaxLevel) RaiseLevel();
            Attach(catalog.Find<AttachmentDefinition>(state.attachment));
            base.Restore(state, catalog);
        }

        public override string Describe()
        {
            if (Definition == null) return "";

            string text = DescribeLevel(level);
            if (!IsMaxLevel) text += $"\n다음 레벨: {DescribeLevel(level + 1)}";
            if (Attachment != null) text += $"\n부착: {Attachment.DisplayName} ({Attachment.DescribeEffect()})";
            return text;
        }

        /// <summary>그 레벨에서 할 수 있는 것. 지금 적용되는 효과를 반영하려면 다시 정의한다.</summary>
        protected virtual string DescribeLevel(int value)
        {
            return Definition.GetDescription(value);
        }
    }
}
