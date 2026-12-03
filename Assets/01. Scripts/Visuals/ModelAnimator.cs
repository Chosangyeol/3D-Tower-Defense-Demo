using TowerDefense.Enemies;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TowerDefense.Visuals
{
    /// <summary>
    /// 모형의 서 있기·이동·공격 동작을 상태에 맞춰 섞어 재생한다. 적에 붙은 모형은 적의 상태를 따르고,
    /// 그 밖의 모형은 서 있기만 한다. 시간은 게임 시간이라 일시정지와 배속을 따른다.
    /// 위치는 게임이 옮기므로 루트 모션을 쓰지 않는다.
    /// </summary>
    public class ModelAnimator : MonoBehaviour
    {
        private const int IdleState = 0;
        private const int MoveState = 1;
        private const int AttackState = 2;
        // 동작이 바뀔 때 섞는 시간(초)
        private const float BlendSeconds = 0.15f;
        // 이보다 느리면 서 있는 것으로 본다 (m/s)
        private const float StillSpeed = 0.05f;

        private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[3];
        private readonly float[] weights = new float[3];

        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private ModelDefinition definition;
        private Enemy enemy;
        private Vector3 lastPosition;
        private float swing;

        public void Play(Animator animator, ModelDefinition model)
        {
            definition = model;
            enemy = GetComponentInParent<Enemy>();
            lastPosition = transform.position;

            graph = PlayableGraph.Create("ModelAnimator");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            AnimationClip[] sources =
            {
                model.Idle,
                model.Move != null ? model.Move : model.Idle,
                model.Attack != null ? model.Attack : model.Idle
            };
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = AnimationClipPlayable.Create(graph, sources[i]);
                graph.Connect(clips[i], 0, mixer, i);
            }
            // 같은 종류의 적이 한 몸처럼 움직이지 않게 시작하는 곳을 어긋나게 한다
            float start = Random.value;
            clips[IdleState].SetTime(start * model.Idle.length);
            clips[MoveState].SetTime(start * sources[MoveState].length);
            weights[IdleState] = 1f;
            mixer.SetInputWeight(IdleState, 1f);
            AnimationPlayableOutput.Create(graph, "Model", animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (!graph.IsValid() || enemy == null || deltaTime <= 0f) return;

            Vector3 offset = transform.position - lastPosition;
            lastPosition = transform.position;
            offset.y = 0f;
            float speed = offset.magnitude / deltaTime;

            if (enemy.IsFrozen)
            {
                for (int i = 0; i < clips.Length; i++) clips[i].SetSpeed(0d);
                return;
            }

            int state = enemy.IsAttacking ? AttackState : speed > StillSpeed ? MoveState : IdleState;
            clips[IdleState].SetSpeed(1d);
            clips[MoveState].SetSpeed(enemy.IsFlying ? 1d : speed / definition.MoveClipSpeed);
            Loop(clips[IdleState]);
            Loop(clips[MoveState]);
            Swing(state == AttackState, deltaTime);

            for (int i = 0; i < clips.Length; i++)
            {
                weights[i] = Mathf.MoveTowards(weights[i], i == state ? 1f : 0f, deltaTime / BlendSeconds);
            }
            float total = weights[0] + weights[1] + weights[2];
            for (int i = 0; i < clips.Length; i++)
            {
                mixer.SetInputWeight(i, total > 0f ? weights[i] / total : 0f);
            }
        }

        // 한 번의 공격 간격에 한 번 휘두른다. 간격보다 긴 동작은 빠르게 재생한다
        private void Swing(bool attacking, float deltaTime)
        {
            AnimationClip clip = clips[AttackState].GetAnimationClip();
            float interval = Mathf.Max(enemy.Definition.AttackInterval, 0.1f);
            swing = attacking ? Mathf.Repeat(swing + deltaTime, interval) : 0f;
            clips[AttackState].SetSpeed(0d);
            clips[AttackState].SetTime(Mathf.Min(swing * Mathf.Max(clip.length / interval, 1f), clip.length));
        }

        // 반복 설정이 꺼진 동작도 되풀이한다
        private static void Loop(AnimationClipPlayable clip)
        {
            double length = clip.GetAnimationClip().length;
            if (length > 0d && clip.GetTime() >= length) clip.SetTime(clip.GetTime() % length);
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
