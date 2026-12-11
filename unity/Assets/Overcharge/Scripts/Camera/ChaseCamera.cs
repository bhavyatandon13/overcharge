using Unity.Cinemachine;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Third-person chase camera built on Cinemachine. A small "target" object glides after the kart and turns
    /// lazily toward its heading, and a Cinemachine camera sits behind that target. The field of view widens
    /// with speed (and more during a boost) for a sense of speed.
    /// </summary>
    public class ChaseCamera : MonoBehaviour
    {
        public KartController kart;
        public CinemachineCamera vcam;
        public float baseFov = 62f, maxFovBonus = 16f;

        Transform target;
        static ChaseCamera current;
        float shakeAmount;

        /// <summary>Kick the camera (crashes, hits, Overdrive). 0.2 = small, 0.6 = big.</summary>
        public static void Shake(float amount) { if (current != null) current.shakeAmount = Mathf.Max(current.shakeAmount, amount); }

        public static ChaseCamera Create(Camera cam, KartController kart)
        {
            if (cam.GetComponent<CinemachineBrain>() == null) cam.gameObject.AddComponent<CinemachineBrain>();

            var go = new GameObject("ChaseCamera");
            var rig = go.AddComponent<ChaseCamera>();
            rig.kart = kart;
            current = rig;

            rig.target = new GameObject("ChaseTarget").transform;
            rig.target.SetPositionAndRotation(kart.transform.position, kart.transform.rotation);

            var vcGo = new GameObject("CM Chase vcam");
            vcGo.transform.SetParent(go.transform);
            rig.vcam = vcGo.AddComponent<CinemachineCamera>();
            rig.vcam.Follow = rig.target;
            rig.vcam.LookAt = rig.target;

            var follow = vcGo.AddComponent<CinemachineFollow>();
            follow.FollowOffset = new Vector3(0f, 2.5f, -5.4f); // close and low: the kart fills the frame, speed feels faster
            var ts = follow.TrackerSettings;
            ts.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
            ts.PositionDamping = new Vector3(0.25f, 0.25f, 0.15f);
            follow.TrackerSettings = ts;

            var composer = vcGo.AddComponent<CinemachineRotationComposer>();
            composer.TargetOffset = new Vector3(0f, 1.0f, 4.5f);
            composer.Damping = new Vector2(0.2f, 0.3f);
            return rig;
        }

        void LateUpdate()
        {
            if (kart == null || target == null) return;
            target.position = Vector3.Lerp(target.position, kart.transform.position, 1f - Mathf.Exp(-14f * Time.deltaTime));
            float yawTurn = kart.Drifting ? 2.5f : 4.5f; // lag behind a bit more in a drift
            target.rotation = Quaternion.Slerp(target.rotation, Quaternion.Euler(0f, kart.transform.eulerAngles.y, 0f), 1f - Mathf.Exp(-yawTurn * Time.deltaTime));

            if (shakeAmount > 0.001f)
            {
                target.position += Random.insideUnitSphere * shakeAmount;
                shakeAmount = Mathf.MoveTowards(shakeAmount, 0f, Time.deltaTime * 1.4f);
            }

            float k = Mathf.Clamp01(Mathf.Abs(kart.Speed) / 30f);
            float fov = baseFov + maxFovBonus * k + (kart.BoostTimer > 0f ? 10f : 0f);
            var lens = vcam.Lens;
            lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, fov, 1f - Mathf.Exp(-4f * Time.deltaTime));
            vcam.Lens = lens;
        }
    }
}
