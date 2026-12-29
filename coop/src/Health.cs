// For the log: what there is to draw and to move when the frame rate drops. The view is watched in View.cs.
using System;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.VFX;

namespace ShipCoop
{
    public sealed class Health
    {
        readonly Action<string> mSay;
        public Health(Action<string> say) { mSay = say; }

        // ---- What is in the scene. One kind each frame, as looking for them takes a while.

        static readonly string[] sKinds = { "drawn", "effects", "particles", "lights", "bodies" };
        readonly string[] mFound = new string[5];
        int mStep = -1;
        float mLongest;

        public void Count() { if (mStep < 0) { mStep = 0; mLongest = 0; } }

        void Look()
        {
            if (mStep < 0) return;
            var start = Time.realtimeSinceStartup;
            switch (mStep)
            {
                case 0: var all = UnityEngine.Object.FindObjectsOfType<Renderer>(); mFound[0] = all.Count(r => r.isVisible) + " of " + all.Length + " things in sight"; break;
                case 1: var effects = UnityEngine.Object.FindObjectsOfType<VisualEffect>(); mFound[1] = effects.Count(e => e.enabled && !e.culled) + " of " + effects.Length + " effects"; break;
                case 2: var particles = UnityEngine.Object.FindObjectsOfType<ParticleSystem>(); mFound[2] = particles.Count(e => e.isPlaying) + " of " + particles.Length + " particle systems playing, " + particles.Sum(e => e.particleCount) + " particles"; break;
                case 3: var lights = UnityEngine.Object.FindObjectsOfType<Light>(); mFound[3] = lights.Count(l => l.enabled) + " lights, " + lights.Count(l => l.enabled && l.shadows != LightShadows.None) + " with shadows"; break;
                case 4: var bodies = UnityEngine.Object.FindObjectsOfType<Rigidbody>(); mFound[4] = bodies.Count(b => !b.isKinematic && !b.IsSleeping()) + " of " + bodies.Length + " bodies moving"; break;
            }
            mLongest = Mathf.Max(mLongest, Time.realtimeSinceStartup - start);
            if (++mStep < sKinds.Length) return;
            mStep = -1;
            mSay("Scene: " + string.Join(", ", mFound) + (mGpuFrames == 0 ? "" : ", graphics card " + (mGpu / mGpuFrames).ToString("F1") + " ms per frame") + ". Memory of the game: " + Profiler.GetTotalAllocatedMemoryLong() / 1048576 + " MB. Screen " +
                Screen.width + "x" + Screen.height + ", quality " + QualitySettings.GetQualityLevel() + ", vsync " + QualitySettings.vSyncCount + ", limit " + Application.targetFrameRate + ". In front " + (mFrames == 0 ? 100 : mFront * 100 / mFrames) + "% of the time. " +
                "An average frame: " + Timing.Average() + ". Physics steps at most " + mMostSteps + " in a frame. View: " + View.Overview() + ". Counting took " + (mLongest * 1000).ToString("F0") + " ms at most");
            mGpu = 0; mGpuFrames = mFrames = mFront = mMostSteps = 0;
        }

        // ---- Every frame

        readonly FrameTiming[] mTimings = new FrameTiming[1];
        double mGpu;
        int mGpuFrames, mFrames, mFront, mSteps, mMostSteps;

        public void FixedUpdate() { mSteps++; }

        public void Update(bool playing)
        {
            mFrames++; if (Application.isFocused) mFront++;
            mMostSteps = Mathf.Max(mMostSteps, mSteps);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, mTimings) > 0 && mTimings[0].gpuFrameTime > 0) { mGpu += mTimings[0].gpuFrameTime; mGpuFrames++; }
            View.Watch(playing);
            mSteps = 0;
            Look();
        }
    }
}
