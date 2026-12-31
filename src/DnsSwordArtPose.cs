using System;
using HutongGames.PlayMaker;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DirectionalNeedleStrike
{
    internal static class DnsSwordArtPose
    {
        private static Fsm arts;
        private static string direction;
        private static HeroController owner;
        private static tk2dSpriteAnimator animator;
        private static MeshFilter originalMesh;
        private static MeshRenderer original;
        private static MeshFilter poseMesh;
        private static MeshRenderer pose;
        private static MaterialPropertyBlock properties;
        private static bool suppressingOriginal;
        private static bool reportedFailure;
        private static float angle;

        // Called by the existing Get Charge Slash action, not by the input loop.
        internal static void Begin(Fsm fsm, string selected)
        {
            if (fsm == null || fsm.Name != "Nail Arts" || (selected != "Up" && selected != "Down")) return;
            if (arts != fsm || direction != selected)
            {
                End();
                arts = fsm;
                direction = selected;
            }
        }

        internal static void End()
        {
            arts = null;
            direction = null;
            angle = 0f;
            Hide();
        }

        internal static void Dispose()
        {
            End();
            ReleaseRenderer();
        }

        private static void ReleaseRenderer()
        {
            Hide();
            if (pose != null) Object.Destroy(pose.gameObject);
            owner = null;
            animator = null;
            originalMesh = null;
            original = null;
            poseMesh = null;
            pose = null;
            properties = null;
        }

        internal static void Tick(bool enabled)
        {
            if (arts == null) return;
            try
            {
                var hero = HeroController.instance;
                var fsmOwner = arts.Owner;
                if (!enabled || hero == null || fsmOwner == null || !fsmOwner.isActiveAndEnabled ||
                    (fsmOwner.transform != hero.transform && !fsmOwner.transform.IsChildOf(hero.transform)))
                {
                    End();
                    return;
                }

                // Setup states can finish before rendering a frame. Never rotate the outgoing clip.
                var state = arts.ActiveStateName;
                int phase = Phase(state);
                if (phase < 0) { End(); return; }
                if (phase == 0) { Hide(); return; }
                if (owner != hero || animator == null || original == null || pose == null)
                {
                    ReleaseRenderer();
                    if (!BindRenderer(hero)) { End(); return; }
                }
                var clip = animator.CurrentClip;
                if (clip == null || !IsSwordArtClip(clip.name) || !original.enabled ||
                    (!suppressingOriginal && original.forceRenderingOff) || originalMesh.sharedMesh == null)
                {
                    Hide();
                    return;
                }

                // The source art faces local -X. Mirror comes from the unmodified parent,
                // so rotating in this local space aims either facing straight up/down.
                var sign = direction == "Up" ? -1f : 1f;
                if (phase == 1)
                    angle = Mathf.MoveTowards(angle, sign * 70f, 1200f * Time.deltaTime);
                else if (phase == 2)
                    angle = sign * 90f;
                else
                    angle = Mathf.MoveTowards(angle, 0f, 1150f * Time.deltaTime);
                if (Mathf.Abs(angle) < 0.01f) { Hide(); return; }

                pose.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                pose.gameObject.layer = original.gameObject.layer;
                poseMesh.sharedMesh = originalMesh.sharedMesh;
                pose.sharedMaterials = original.sharedMaterials;
                pose.sortingLayerID = original.sortingLayerID;
                pose.sortingOrder = original.sortingOrder;
                original.GetPropertyBlock(properties);
                pose.SetPropertyBlock(properties);
                original.forceRenderingOff = true;
                suppressingOriginal = true;
                pose.enabled = true;
            }
            catch (Exception error)
            {
                End();
                ReleaseRenderer();
                if (!reportedFailure)
                {
                    reportedFailure = true;
                    Debug.LogWarning("Directional Needle Strike: sword-art pose reverted to vanilla: " + error);
                }
            }
        }

        private static bool BindRenderer(HeroController hero)
        {
            if (hero.AnimCtrl == null) return false;
            animator = hero.AnimCtrl.GetComponent<tk2dSpriteAnimator>();
            if (animator == null || animator.Sprite == null) return false;
            var sprite = animator.Sprite;
            original = sprite.GetComponent<MeshRenderer>();
            originalMesh = sprite.GetComponent<MeshFilter>();
            if (original == null || originalMesh == null) return false;

            // Read the live TK2D mesh. Do not clone the hero or replace the animator,
            // animation events, sprite frames, attack objects, or colliders.
            var visual = new GameObject("DNS Sword Art Body");
            visual.transform.SetParent(original.transform, false);
            poseMesh = visual.AddComponent<MeshFilter>();
            pose = visual.AddComponent<MeshRenderer>();
            pose.enabled = false;
            pose.shadowCastingMode = original.shadowCastingMode;
            pose.receiveShadows = original.receiveShadows;
            pose.lightProbeUsage = original.lightProbeUsage;
            pose.reflectionProbeUsage = original.reflectionProbeUsage;
            pose.probeAnchor = original.probeAnchor;
            pose.motionVectorGenerationMode = original.motionVectorGenerationMode;
            properties = new MaterialPropertyBlock();
            owner = hero;
            return true;
        }

        private static void Hide()
        {
            if (pose != null) pose.enabled = false;
            if (suppressingOriginal && original != null) original.forceRenderingOff = false;
            suppressingOriginal = false;
        }

        private static bool IsSwordArtClip(string clip)
        {
            return clip == "Slash_Charged" || clip == "Slash_Charged_Loop" ||
                clip == "NeedleArt Dash" || clip == "Needle Art Antic" || clip == "Needle Art Attack";
        }

        private static int Phase(string state)
        {
            if (state == "Get Charge Slash" || state == "Take Control" || state == "Wallslide?" ||
                state == "Set Finished" || state == "Antic Type" || state == "Set Nml" || state == "Set Rage" ||
                state == "In Rage Mode?" || state == "Lunge?" || state == "State 1") return 0;
            if (state == "Antic" || state == "Antic Rpr" || state == "Antic Drill" || state == "Wanderer Antic" ||
                state == "Warrior Antic" || state == "Warrior2 Antic" || state == "SF Antic") return 1;
            if (state == "Facing?" || state == "Left" || state == "Right" || state == "Do Slash" || state == "Do Lunge" ||
                state == "Do Spin" || state == "Queued Spin" || state == "Loop Spin" || state == "Begin Spin" ||
                state == "Wanderer Attack" || state == "Warrior Attack" || state == "Warrior2 Leap" || state == "Warrior2 Slash" ||
                state == "Reaper Kickoff" || state == "Shaman Kickoff" || state == "Slash Recoil?" || state == "Drill Sfx" ||
                state == "SF Attack") return 2;
            if (state == "Regain Partial Control" || state == "Lunge Decel" || state == "Warrior2 End" ||
                state == "Wanderer DmgBrake" || state == "Warrior DmgBrake") return 3;
            return -1;
        }
    }
}
