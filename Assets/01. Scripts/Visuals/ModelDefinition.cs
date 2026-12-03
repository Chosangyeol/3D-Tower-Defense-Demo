using System;
using System.Collections.Generic;
using TowerDefense.Data;
using UnityEngine;

namespace TowerDefense.Visuals
{
    /// <summary>
    /// 기본 도형 대신 보여줄 모형 하나. 모형 파일은 에셋 스토어의 것이라 저장소에 없을 수 있고, 그때는 도형이
    /// 그대로 보인다. 머티리얼은 URP에서 쓸 수 있게 따로 만든 것으로 바꿔 끼운다.
    /// </summary>
    [CreateAssetMenu(menuName = "Tower Defense/Model")]
    [GameDataCategory("모형", "Models", 80)]
    public class ModelDefinition : GameData
    {
        /// <summary>모형의 머티리얼을 바꿔 끼우는 짝.</summary>
        [Serializable]
        public struct MaterialSwap
        {
            public Material from;
            public Material to;
        }

        [Tooltip("여럿이면 놓인 순서대로 번갈아 쓴다")]
        [SerializeField] private List<GameObject> models = new List<GameObject>();
        [SerializeField] private List<MaterialSwap> materials = new List<MaterialSwap>();
        /// <summary>이어서 보여주는 공격 동작 하나. 시간은 그 동작 파일 안의 초다.</summary>
        [Serializable]
        public struct AttackMotion
        {
            public AnimationClip clip;
            [Tooltip("휘두르는 순간. 마법이 나가는 때에 맞춘다")]
            public float strikeTime;
            [Tooltip("시전 간격이 끝나는 때에 맞추는 곳. 이어서 공격하면 여기서 다음 동작으로 넘어간다")]
            public float chainTime;
        }

        [Tooltip("모형의 크기 비율 (붙는 오브젝트의 크기와 상관없는 값)")]
        [SerializeField] private Vector3 scale = Vector3.one;
        [Tooltip("붙는 오브젝트의 기준점에서 떨어진 위치")]
        [SerializeField] private Vector3 offset;
        [SerializeField] private float yaw;
        [Tooltip("놓인 순서에 따라 90도 단위로 돌려 놓는다 (나무, 바위)")]
        [SerializeField] private bool turnVariants;
        [Tooltip("보이지 않게 할 모형 안의 오브젝트 이름")]
        [SerializeField] private List<string> hiddenParts = new List<string>();
        [Tooltip("타워의 회전하는 부분으로 옮길 모형 안의 오브젝트 이름")]
        [SerializeField] private string turretPart;

        [Header("동작 (비우면 서 있는 동작을 쓴다)")]
        [SerializeField] private AnimationClip idle;
        [SerializeField] private AnimationClip move;
        [SerializeField] private AnimationClip attack;
        [Tooltip("이동 동작이 제 속도로 보이는 이동 속도(m/s)")]
        [SerializeField, Min(0.01f)] private float moveClipSpeed = 1f;

        [Header("플레이어만. 위의 이동은 앞으로 달리기다")]
        [SerializeField] private AnimationClip moveBack;
        [SerializeField] private AnimationClip moveLeft;
        [SerializeField] private AnimationClip moveRight;
        [Tooltip("공중에 있을 때")]
        [SerializeField] private AnimationClip fall;
        [Tooltip("공격할 때 차례로 이어서 보여주는 동작. 비우면 위의 공격 동작 하나를 쓴다")]
        [SerializeField] private List<AttackMotion> attackMotions = new List<AttackMotion>();

        [Header("손에 든 것 (사람 뼈대만)")]
        [SerializeField] private GameObject held;
        [SerializeField] private HumanBodyBones heldBone = HumanBodyBones.RightHand;
        [Tooltip("손에서 떨어진 위치와 방향. 모형의 방향을 기준으로 한다")]
        [SerializeField] private Vector3 heldOffset;
        [SerializeField] private Vector3 heldRotation;
        [SerializeField] private Vector3 heldScale = Vector3.one;

        public IReadOnlyList<MaterialSwap> Materials => materials;
        public Vector3 Scale => scale;
        public Vector3 Offset => offset;
        public float Yaw => yaw;
        public bool TurnVariants => turnVariants;
        public IReadOnlyList<string> HiddenParts => hiddenParts;
        public string TurretPart => turretPart;
        public AnimationClip Idle => idle;
        public AnimationClip Move => move;
        public AnimationClip Attack => attack;
        public float MoveClipSpeed => moveClipSpeed;
        public AnimationClip MoveBack => moveBack;
        public AnimationClip MoveLeft => moveLeft;
        public AnimationClip MoveRight => moveRight;
        public AnimationClip Fall => fall;
        public IReadOnlyList<AttackMotion> AttackMotions => attackMotions;
        public GameObject Held => held;
        public HumanBodyBones HeldBone => heldBone;
        public Vector3 HeldOffset => heldOffset;
        public Vector3 HeldRotation => heldRotation;
        public Vector3 HeldScale => heldScale;

        /// <summary>순서에 맞는 모형. 파일이 없으면 null.</summary>
        public GameObject Pick(int order)
        {
            if (models.Count == 0) return null;

            GameObject picked = models[Mathf.Abs(order) % models.Count];
            return picked != null ? picked : null;
        }
    }
}
