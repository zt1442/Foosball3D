using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Camera rig: holds the authored camera transform from TableConfig and
    /// adds a small decaying shake on hard shots / goals. Scripted shake
    /// (no Cinemachine — not installed). Cosmetic only — UnityEngine.Random
    /// is allowed here.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        Vector3 _basePosition;
        float _shakeTime;
        float _shakeDuration = 0.3f;
        float _shakeAmplitude;

        void Awake()
        {
            _basePosition = transform.position;
        }

        /// <summary>Trigger a shake. amplitude 0..1 scales the offset.</summary>
        public void Shake(float amplitude)
        {
            if (!GameSettings.ScreenShake) return;
            _shakeAmplitude = Mathf.Clamp01(amplitude);
            _shakeTime = _shakeDuration;
        }

        void LateUpdate()
        {
            if (_shakeTime <= 0f)
            {
                if (transform.position != _basePosition) transform.position = _basePosition;
                return;
            }
            _shakeTime -= Time.deltaTime;
            float k = Mathf.Clamp01(_shakeTime / _shakeDuration);
            Vector3 offset = new Vector3(
                Random.Range(-1f, 1f) * 0.12f * _shakeAmplitude * k,
                Random.Range(-1f, 1f) * 0.08f * _shakeAmplitude * k,
                0f);
            transform.position = _basePosition + offset;
        }

        /// <summary>Re-read the authored base position (used after SceneBuilder moves the camera).</summary>
        public void CaptureBasePosition() => _basePosition = transform.position;
    }
}
