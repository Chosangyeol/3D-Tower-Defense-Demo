using TowerDefense.Magic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TowerDefense.Visuals
{
    /// <summary>
    /// 플레이어 모형의 동작: 서 있기, 네 방향 달리기, 공중, 그리고 윗몸만 휘두르는 시전. 몸은 보는 쪽을 향한 채
    /// 움직이는 방향에 따라 달리기 동작을 섞는다. 시간은 게임 시간이며, 위치는 게임이 옮기므로 루트 모션을 쓰지 않는다.
    /// </summary>
    public class PlayerAnimator : MonoBehaviour
    {
        private const int Idle = 0;
        private const int Forward = 1;
        private const int Back = 2;
        private const int Left = 3;
        private const int Right = 4;
        private const int Fall = 5;
        private const int Count = 6;
        // 동작이 바뀔 때 섞는 시간(초)
        private const float BlendSeconds = 0.12f;
        // 이보다 느리면 서 있는 것으로 본다 (m/s)
        private const float StillSpeed = 0.5f;
        // 달리기 동작의 재생 속도 범위
        private const float MinRate = 0.6f;
        private const float MaxRate = 2.2f;
        // 바닥에서 잠깐 떨어지는 것은 공중으로 보지 않는다
        private const float AirDelay = 0.1f;
        // 한 번 휘두르는 시간과 그 뒤에 윗몸이 돌아오는 시간(초)
        private const float CastSeconds = 0.4f;
        private const float CastFadeSeconds = 0.12f;

        private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[Count];
        private readonly float[] weights = new float[Count];

        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationLayerMixerPlayable layers;
        private AnimationClipPlayable cast;
        private AvatarMask upperBody;
        private ModelDefinition definition;
        private CharacterController controller;
        private PlayerSpellCaster caster;
        private PlayerSkills skills;
        private Vector3 lastPosition;
        private float runPhase;
        private float airTime;
        private float castTime = float.MaxValue;
        private float castWeight;

        public void Play(Animator animator, ModelDefinition model, CharacterController body)
        {
            definition = model;
            controller = body;
            lastPosition = body.transform.position;

            graph = PlayableGraph.Create("PlayerAnimator");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, Count);
            AnimationClip[] sources =
            {
                model.Idle, Or(model.Move), Or(model.MoveBack), Or(model.MoveLeft), Or(model.MoveRight), Or(model.Fall)
            };
            for (int i = 0; i < Count; i++)
            {
                clips[i] = AnimationClipPlayable.Create(graph, sources[i]);
                graph.Connect(clips[i], 0, mixer, i);
            }
            weights[Idle] = 1f;
            mixer.SetInputWeight(Idle, 1f);

            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(mixer, 0, layers, 0);
            layers.SetInputWeight(0, 1f);
            cast = AnimationClipPlayable.Create(graph, Or(model.Attack));
            cast.SetSpeed(0d);
            graph.Connect(cast, 0, layers, 1);
            upperBody = CreateUpperBodyMask();
            layers.SetLayerMaskFromAvatarMask(1, upperBody);

            AnimationPlayableOutput.Create(graph, "Player", animator).SetSourcePlayable(layers);
            graph.Play();

            caster = body.GetComponent<PlayerSpellCaster>();
            skills = body.GetComponent<PlayerSkills>();
            if (caster != null) caster.Casted += Swing;
            if (skills != null) skills.Used += Swing;
        }

        private AnimationClip Or(AnimationClip clip)
        {
            return clip != null ? clip : definition.Idle;
        }

        // 다리와 몸의 위치는 이동 동작을 그대로 두고, 윗몸만 덮는다
        private static AvatarMask CreateUpperBodyMask()
        {
            var mask = new AvatarMask();
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
            {
                bool upper = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head
                             || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                             || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers;
                mask.SetHumanoidBodyPartActive(part, upper);
            }
            return mask;
        }

        private void Swing()
        {
            if (definition.Attack != null) castTime = 0f;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (!graph.IsValid() || deltaTime <= 0f) return;

            Transform body = controller.transform;
            Vector3 offset = body.position - lastPosition;
            lastPosition = body.position;
            offset.y = 0f;
            Vector3 local = body.InverseTransformDirection(offset / deltaTime);
            float speed = offset.magnitude / deltaTime;
            airTime = controller.enabled && !controller.isGrounded ? airTime + deltaTime : 0f;

            Move(local, speed, airTime > AirDelay, deltaTime);
            Cast(deltaTime);
        }

        private void Move(Vector3 local, float speed, bool airborne, float deltaTime)
        {
            var wanted = new float[Count];
            if (airborne) wanted[Fall] = 1f;
            else if (speed < StillSpeed) wanted[Idle] = 1f;
            else
            {
                float sum = Mathf.Abs(local.x) + Mathf.Abs(local.z);
                wanted[Forward] = Mathf.Max(local.z, 0f) / sum;
                wanted[Back] = Mathf.Max(-local.z, 0f) / sum;
                wanted[Left] = Mathf.Max(-local.x, 0f) / sum;
                wanted[Right] = Mathf.Max(local.x, 0f) / sum;
            }

            float total = 0f;
            for (int i = 0; i < Count; i++)
            {
                weights[i] = Mathf.MoveTowards(weights[i], wanted[i], deltaTime / BlendSeconds);
                total += weights[i];
            }
            for (int i = 0; i < Count; i++) mixer.SetInputWeight(i, total > 0f ? weights[i] / total : 0f);

            // 네 방향의 발이 어긋나지 않게 같은 박자로 돌린다
            float rate = Mathf.Clamp(speed / definition.MoveClipSpeed, MinRate, MaxRate);
            float cycle = clips[Forward].GetAnimationClip().length;
            if (cycle > 0f) runPhase = Mathf.Repeat(runPhase + deltaTime * rate / cycle, 1f);
            for (int i = Forward; i <= Right; i++)
            {
                clips[i].SetSpeed(0d);
                clips[i].SetTime(runPhase * clips[i].GetAnimationClip().length);
            }
            Loop(clips[Idle]);
            Loop(clips[Fall]);
        }

        private void Cast(float deltaTime)
        {
            bool casting = castTime < CastSeconds;
            if (casting)
            {
                castTime += deltaTime;
                cast.SetTime(Mathf.Clamp01(castTime / CastSeconds) * cast.GetAnimationClip().length);
            }
            castWeight = Mathf.MoveTowards(castWeight, casting ? 1f : 0f, deltaTime / CastFadeSeconds);
            layers.SetInputWeight(1, castWeight);
        }

        // 반복 설정이 꺼진 동작도 되풀이한다
        private static void Loop(AnimationClipPlayable clip)
        {
            double length = clip.GetAnimationClip().length;
            if (length > 0d && clip.GetTime() >= length) clip.SetTime(clip.GetTime() % length);
        }

        private void OnDestroy()
        {
            if (caster != null) caster.Casted -= Swing;
            if (skills != null) skills.Used -= Swing;
            if (graph.IsValid()) graph.Destroy();
            if (upperBody != null) Destroy(upperBody);
        }
    }
}
