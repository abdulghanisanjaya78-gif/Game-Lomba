using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;

namespace Cutscenes
{
    /// <summary>Global flag so gameplay scripts can ignore input during a cutscene.</summary>
    public static class CutsceneState
    {
        public static bool IsActive { get; private set; }
        public static event Action<bool> Changed;

        internal static void Set(bool active)
        {
            if (IsActive == active) return;
            IsActive = active;
            Changed?.Invoke(active);
        }
    }

    [RequireComponent(typeof(PlayableDirector))]
    public class CutsceneController : MonoBehaviour
    {
        [SerializeField] private PlayableDirector director;
        [SerializeField] private bool allowSkip = true;
        [SerializeField] private bool playOnStart = false;

        public UnityEvent onStarted;
        public UnityEvent onFinished;

        public bool IsPlaying { get; private set; }
        public PlayableDirector Director => director;

        private void Awake()
        {
            if (director == null) director = GetComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.stopped += HandleStopped;
        }

        private void Start()
        {
            if (playOnStart) Play();
        }

        private void OnDestroy()
        {
            if (director != null) director.stopped -= HandleStopped;
            if (IsPlaying) CutsceneState.Set(false);
        }

        public void Play()
        {
            if (IsPlaying || director == null) return;
            IsPlaying = true;
            CutsceneState.Set(true);
            onStarted?.Invoke();
            director.time = 0;
            director.Play();
        }

        /// <summary>Jump to the end state, then stop. Call from your skip button/input.</summary>
        public void Skip()
        {
            if (!IsPlaying || !allowSkip || director == null) return;
            director.time = director.duration;
            director.Evaluate();
            director.Stop();
        }

        private void HandleStopped(PlayableDirector d)
        {
            if (d != director || !IsPlaying) return;
            IsPlaying = false;
            CutsceneState.Set(false);
            onFinished?.Invoke();
        }
    }
}
