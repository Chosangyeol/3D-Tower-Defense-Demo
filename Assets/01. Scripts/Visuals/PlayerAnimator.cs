using System.Collections.Generic;
using TowerDefense.Player;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TowerDefense.Visuals
{
    /// <summary>
    /// 플레이어 모형의 동작: 서 있기, 네 방향 달리기, 공중, 공격. 몸은 보는 쪽을 향한 채 움직이는 방향에 따라 달리기
    /// 동작을 섞는다. 공격은 서서 하며 여러 동작을 차례로 이어 보여주고, 마법이 나가는 때에 휘두르는 순간이 오게
    /// 재생 속도를 맞춘다. 동작은 보이는 것만이며 위력과 간격은 마법 데이터를 따른다.
    /// 시간은 게임 시간이며, 위치는 게임이 옮기므로 루트 모션을 쓰지 않는다.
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
        // 공격을 쉰 지 이보다 오래되면 첫 동작부터 다시 한다(초)
        private const float ComboResetSeconds = 0.8f;
        // 공격 동작으로 들어가는 시간(초). 휘두르기 전에 자세가 잡히게 짧게 둔다
        private const float AttackFadeSeconds = 0.08f;
        // 휘두르는 순간을 정하지 않은 동작은 이 지점에서 휘두르는 것으로 본다
        private const float DefaultStrike = 0.4f;

        private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[Count];
        private readonly float[] weights = new float[Count];
        private readonly List<AnimationClipPlayable> combo = new List<AnimationClipPlayable>();
        private readonly List<ModelDefinition.AttackMotion> motions = new List<ModelDefinition.AttackMotion>();

        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationMixerPlayable attacks;
        private AnimationLayerMixerPlayable layers;
        private ModelDefinition definition;
        private CharacterController controller;
        private FirstPersonController movement;
        private float[] comboWeights;
        private Vector3 lastPosition;
        private float runPhase;
        private float airTime;
        private int step = -1;
        private float stepStart;
        private float strikeSeconds;
        private float motionSeconds;
        private float clipTime;
        private bool swinging;
        private float restTime = float.MaxValue;
        private float attackWeight;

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
            CreateAttacks();

            AnimationPlayableOutput.Create(graph, "Player", animator).SetSourcePlayable(layers);
            graph.Play();

            movement = body.GetComponent<FirstPersonController>();
            if (movement != null) movement.StoodToAttack += Attack;
        }

        // 공격 동작들은 서 있기·달리기를 통째로 덮는 층에 둔다
        private void CreateAttacks()
        {
            foreach (ModelDefinition.AttackMotion motion in definition.AttackMotions)
            {
                if (motion.clip != null) motions.Add(motion);
            }
            if (motions.Count == 0 && definition.Attack != null)
            {
                motions.Add(new ModelDefinition.AttackMotion
                {
                    clip = definition.Attack,
                    strikeTime = definition.Attack.length * DefaultStrike,
                    chainTime = definition.Attack.length
                });
            }

            attacks = AnimationMixerPlayable.Create(graph, motions.Count);
            comboWeights = new float[motions.Count];
            for (int i = 0; i < motions.Count; i++)
            {
                AnimationClipPlayable clip = AnimationClipPlayable.Create(graph, motions[i].clip);
                clip.SetSpeed(0d);
                graph.Connect(clip, 0, attacks, i);
                combo.Add(clip);
            }
            graph.Connect(attacks, 0, layers, 1);
        }

        private AnimationClip Or(AnimationClip clip)
        {
            return clip != null ? clip : definition.Idle;
        }

        // 공격할 때마다 다음 동작으로 넘어간다
        private void Attack(float strike, float seconds)
        {
            // 아직 휘두르기 전이면 바꾸지 않는다 (공격하는 중에 스킬을 쓴 때)
            if (combo.Count == 0 || (swinging && Time.time - stepStart < strikeSeconds)) return;

            step = step < 0 || restTime > ComboResetSeconds ? 0 : (step + 1) % combo.Count;
            stepStart = Time.time;
            strikeSeconds = strike;
            motionSeconds = seconds;
            clipTime = 0f;
            swinging = true;
            restTime = 0f;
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
            PlayAttack(speed, deltaTime);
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

        // 서 있는 동안에는 동작을 마친 자세로 다음 공격을 기다리고, 움직일 수 있게 된 뒤에 걸으면 바로 거둔다
        private void PlayAttack(float speed, float deltaTime)
        {
            if (step < 0) return;

            bool standing = movement != null && movement.IsStanding;
            if (!standing && speed >= StillSpeed) swinging = false;
            if (swinging) Swing();
            if (swinging || standing) restTime = 0f;
            else restTime += deltaTime;

            combo[step].SetTime(clipTime);

            float total = 0f;
            for (int i = 0; i < combo.Count; i++)
            {
                // 처음 들어갈 때는 층의 비중으로 섞으므로 동작은 바로 고른다
                float wanted = i == step ? 1f : 0f;
                comboWeights[i] = attackWeight <= 0f
                    ? wanted
                    : Mathf.MoveTowards(comboWeights[i], wanted, deltaTime / BlendSeconds);
                total += comboWeights[i];
            }
            for (int i = 0; i < combo.Count; i++) attacks.SetInputWeight(i, total > 0f ? comboWeights[i] / total : 0f);

            bool shown = swinging || standing;
            attackWeight = Mathf.MoveTowards(attackWeight, shown ? 1f : 0f,
                deltaTime / (shown ? AttackFadeSeconds : BlendSeconds));
            layers.SetInputWeight(1, attackWeight);
        }

        // 휘두르는 순간까지와 그 뒤를 따로 늘이고 줄인다. 간격이 지나도 새 공격이 없으면 같은 속도로 끝까지 거둔다
        private void Swing()
        {
            ModelDefinition.AttackMotion motion = motions[step];
            float elapsed = Time.time - stepStart;
            clipTime = elapsed < strikeSeconds
                ? motion.strikeTime * elapsed / strikeSeconds
                : motion.strikeTime + (elapsed - strikeSeconds) * (motion.chainTime - motion.strikeTime)
                  / Mathf.Max(motionSeconds - strikeSeconds, 0.01f);
            if (clipTime < motion.clip.length) return;

            clipTime = motion.clip.length;
            swinging = false;
        }

        // 반복 설정이 꺼진 동작도 되풀이한다
        private static void Loop(AnimationClipPlayable clip)
        {
            double length = clip.GetAnimationClip().length;
            if (length > 0d && clip.GetTime() >= length) clip.SetTime(clip.GetTime() % length);
        }

        private void OnDestroy()
        {
            if (movement != null) movement.StoodToAttack -= Attack;
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
