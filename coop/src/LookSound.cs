// A light hiss while you turn yourself by looking around. It is the game's own thruster sound, only quieter. Rolling has a
// sound of its own in the game, but that one can hardly be heard.
using System;
using UnityEngine;

namespace ShipCoop
{
    public static class LookSound
    {
        const float Linger = 0.12f;   // seconds, so that small pauses in moving the mouse don't make it stutter
        public static float Volume = 0.5f;   // next to the ordinary thrusters
        public static int Started;
        static readonly System.Reflection.MethodInfo sVolume = HarmonyLib.AccessTools.Method(typeof(AkSoundEngine).Assembly.GetType("AkSoundEnginePINVOKE"), "CSharp_SetGameObjectOutputBusVolume");
        static GameObject sSource;
        static bool sPlaying;
        static float sLast = -1;

        public static void Update()
        {
            var push = Doing.Push();
            var on = (push & (Push.LookLeft | Push.LookRight | Push.LookUp | Push.LookDown)) != 0;
            if (on) { sLast = Time.realtimeSinceStartup; Aim(push); }
            else if (sPlaying && Time.realtimeSinceStartup - sLast > Linger) Stop();
        }

        // The game's sound goes on until it is told to stop.
        public static void Stop()
        {
            var was = sPlaying; sPlaying = false;
            if (was && sSource != null) { Post("sfx_mech_thruster_stop"); Set("ThrustXAxis", 0); Set("ThrustYAxis", 0); }
        }

        static uint Post(string name) { return AkSoundEngine.PostEvent(Listening.Id(name).ObjectID, sSource); }
        static void Set(string name, float value) { AkSoundEngine.SetRTPCValue(Listening.Id(name).ObjectID, value, sSource); }
        // For every listener, which the game's own way of calling this can't do.
        public static void Loud(GameObject source, float volume) { sVolume.Invoke(null, new object[] { AkSoundEngine.GetAkGameObjectID(source), ulong.MaxValue, volume }); }
        static float Way(Push push, Push more, Push less) { return (push & more) != 0 ? 1 : (push & less) != 0 ? -1 : 0; }

        static void Aim(Push push)
        {
            if (sSource == null)
            {
                var eyes = LynxCameraController.MainCameraTransform;
                if (eyes == null) return;
                sSource = new GameObject("look jets");
                sSource.transform.SetParent(eyes, false);
                sSource.AddComponent<AkGameObj>();
                Set("Durability_Thruster", 100);
                sPlaying = false;
            }
            Set("ThrustXAxis", Way(push, Push.LookRight, Push.LookLeft));
            Set("ThrustYAxis", Way(push, Push.LookUp, Push.LookDown));
            Loud(sSource, Volume);
            Set("Thruster_Damper", 1);   // every frame, as starting the sound turns it down again
            if (sPlaying) return;
            if (Post("sfx_mech_thruster_start") == 0) throw new Exception("the game has no such sound");
            sPlaying = true;
            Started++;
        }
    }

    sealed class LookSoundFeature : Feature
    {
        public override FeatureId Is => FeatureId.LookSound;
        public override When Runs => When.Always;
        public override bool Wanted => LookSound.Volume > 0;
        public override void Update() { LookSound.Update(); }
        public override void End() { LookSound.Stop(); }
    }
}
