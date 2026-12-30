using UnityEngine;

namespace U3DFeitian
{
    /// <summary>
    /// Playable / Summonable 3D Flying Fairy controller for MAGIC CUBE ARENA.
    /// Supports smooth floating hover, directional glide with body banking,
    /// summon scale-in animation, and drum-wave attack trigger.
    /// </summary>
    public class FeitianCharacterController : MonoBehaviour
    {
        [Header("Flight & Hover")]
        public float baseHoverHeight = 0.65f;
        public float hoverAmplitude = 0.12f;
        public float hoverFrequency = 1.8f;
        public float moveSpeed = 4.5f;
        public float turnSpeed = 8.0f;
        public float maxBankAngle = 18.0f;

        [Header("Summon Intro")]
        public float summonDuration = 0.6f;
        public bool playSummonOnStart = true;

        [Header("References")]
        public Transform visualRoot;
        public Animator animator;
        public FeitianRibbonSpringBone ribbonPhysics;

        private float _summonTimer;
        private bool _isSummoning;
        private Vector3 _currentVelocity;

        private void Start()
        {
            if (visualRoot == null) visualRoot = transform;
            if (playSummonOnStart) TriggerSummon();
        }

        public void TriggerSummon()
        {
            _isSummoning = true;
            _summonTimer = 0f;
            visualRoot.localScale = Vector3.one * 0.05f;
        }

        public void TriggerDrumWaveAttack()
        {
            if (animator != null)
            {
                animator.SetTrigger("AttackDrum");
            }
        }

        private void Update()
        {
            UpdateSummonIntro();
            UpdateMovementAndHover();
        }

        private void UpdateSummonIntro()
        {
            if (!_isSummoning) return;
            _summonTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_summonTimer / Mathf.Max(0.05f, summonDuration));
            // Smooth ease-out back feel
            float s = 1f - Mathf.Pow(1f - t, 3f);
            visualRoot.localScale = Vector3.one * Mathf.Lerp(0.05f, 1f, s);
            if (t >= 1f) _isSummoning = false;
        }

        private void UpdateMovementAndHover()
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            Vector3 inputDir = new Vector3(h, 0f, v);
            if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

            Vector3 targetVel = inputDir * moveSpeed;
            _currentVelocity = Vector3.Lerp(_currentVelocity, targetVel, Time.deltaTime * 6f);
            transform.position += _currentVelocity * Time.deltaTime;

            // Floating hover offset on Y
            float bob = Mathf.Sin(Time.time * hoverFrequency) * hoverAmplitude;
            Vector3 pos = transform.position;
            pos.y = baseHoverHeight + bob;
            transform.position = pos;

            // Smooth facing + graceful flying bank tilt
            if (_currentVelocity.sqrMagnitude > 0.04f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_currentVelocity.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
            }

            if (visualRoot != null && visualRoot != transform)
            {
                Vector3 localVel = transform.InverseTransformDirection(_currentVelocity);
                float pitch = Mathf.Clamp(localVel.z / moveSpeed, -1f, 1f) * maxBankAngle * 0.7f;
                float roll = -Mathf.Clamp(localVel.x / moveSpeed, -1f, 1f) * maxBankAngle;
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.Euler(pitch, 0f, roll), Time.deltaTime * 6f);
            }

            // Feed inverse movement wind into ribbon physics for natural trailing
            if (ribbonPhysics != null)
            {
                Vector3 trailWind = -_currentVelocity * 0.65f + new Vector3(0f, 0.25f, -0.8f);
                ribbonPhysics.windDirection = trailWind;
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                TriggerDrumWaveAttack();
            }
        }
    }
}
