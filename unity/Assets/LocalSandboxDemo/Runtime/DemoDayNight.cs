using UnityEngine;

namespace Code2Create.UnitySandbox.LocalDemo
{
    internal readonly struct DemoSkySample
    {
        internal readonly Vector3 McSunDir;
        internal readonly Vector3 McMoonDir;
        internal readonly Vector3 UnitySunDir;
        internal readonly Vector3 UnityMoonDir;
        internal readonly Vector3 UnityLightDir;
        internal readonly Vector3 UnityOrbitPoleUp;
        internal readonly float DayFactor;
        internal readonly float NightFactor;
        internal readonly float TwilightFactor;
        internal readonly Color SkyColor;
        internal readonly Color LightColor;
        internal readonly float LightIntensity;
        internal readonly float ShadowStrength;
        internal readonly Color AmbientSkyColor;
        internal readonly Color AmbientEquatorColor;
        internal readonly Color AmbientGroundColor;
        internal readonly float ReflectionIntensity;
        internal readonly float LanternEmissionScale;
        internal readonly float PointLightIntensity;

        internal DemoSkySample(
            Vector3 mcSunDir,
            Vector3 mcMoonDir,
            Vector3 unitySunDir,
            Vector3 unityMoonDir,
            Vector3 unityLightDir,
            Vector3 unityOrbitPoleUp,
            float dayFactor,
            float nightFactor,
            float twilightFactor,
            Color skyColor,
            Color lightColor,
            float lightIntensity,
            float shadowStrength,
            Color ambientSkyColor,
            Color ambientEquatorColor,
            Color ambientGroundColor,
            float reflectionIntensity,
            float lanternEmissionScale,
            float pointLightIntensity)
        {
            McSunDir = mcSunDir;
            McMoonDir = mcMoonDir;
            UnitySunDir = unitySunDir;
            UnityMoonDir = unityMoonDir;
            UnityLightDir = unityLightDir;
            UnityOrbitPoleUp = unityOrbitPoleUp;
            DayFactor = dayFactor;
            NightFactor = nightFactor;
            TwilightFactor = twilightFactor;
            SkyColor = skyColor;
            LightColor = lightColor;
            LightIntensity = lightIntensity;
            ShadowStrength = shadowStrength;
            AmbientSkyColor = ambientSkyColor;
            AmbientEquatorColor = ambientEquatorColor;
            AmbientGroundColor = ambientGroundColor;
            ReflectionIntensity = reflectionIntensity;
            LanternEmissionScale = lanternEmissionScale;
            PointLightIntensity = pointLightIntensity;
        }
    }

    internal sealed class DemoDayNightState
    {
        internal float Tick = DemoDayNight.DefaultStartTick;
        internal bool IsRunning = true;
        internal float TicksPerSecond = DemoDayNight.DefaultTicksPerSecond;
        internal float LastShadowTick = -1f;
        internal bool ForceShadowSync = true;
        internal float LastAppliedNightFactor = -1f;

        internal int TickInt => Mathf.FloorToInt(DemoDayNight.WrapTick(Tick)) % 24000;
        internal int DisplayTickInt => IsRunning ? (TickInt / 20) * 20 : TickInt;

        internal void Step(float dtSeconds)
        {
            if (IsRunning && !float.IsNaN(dtSeconds) && !float.IsInfinity(dtSeconds) && dtSeconds > 0f)
            {
                Tick = DemoDayNight.WrapTick(Tick + Mathf.Min(dtSeconds, 0.5f) * TicksPerSecond);
            }
        }

        internal void SetTick(float tick)
        {
            Tick = DemoDayNight.WrapTick(tick);
            ForceShadowSync = true;
        }

        internal void ToggleRunning()
        {
            IsRunning = !IsRunning;
            ForceShadowSync = true;
        }

        internal void Reset()
        {
            Tick = DemoDayNight.DefaultStartTick;
            IsRunning = true;
            TicksPerSecond = DemoDayNight.DefaultTicksPerSecond;
            LastShadowTick = -1f;
            ForceShadowSync = true;
            LastAppliedNightFactor = -1f;
        }

        internal float QuantizeShadowTick()
        {
            float wrapped = DemoDayNight.WrapTick(Tick);
            if (IsRunning && !ForceShadowSync)
            {
                return Mathf.Floor(wrapped / DemoDayNight.ShadowStepTicks) * DemoDayNight.ShadowStepTicks;
            }
            return wrapped;
        }
    }

    internal static class DemoDayNight
    {
        internal const float TicksPerDay = 24000f;
        internal const float DefaultTicksPerSecond = 20f;
        internal const float DefaultStartTick = 1000f;
        internal const float CulminationAltitudeDeg = 55f;
        internal const float ShadowStepTicks = 20f;

        internal const float TickMorning = 1000f;
        internal const float TickNoon = 6000f;
        internal const float TickSunset = 12000f;
        internal const float TickNight = 18000f;

        internal static readonly float[] PresetTicks =
        {
            TickMorning,
            TickNoon,
            TickSunset,
            TickNight
        };

        internal static float WrapTick(float tick)
        {
            if (float.IsNaN(tick) || float.IsInfinity(tick))
            {
                return DefaultStartTick;
            }
            return WrapPositive(tick, TicksPerDay);
        }

        internal static void TickToClockHm(float tick, out int hour, out int minute)
        {
            float wrapped = WrapTick(tick);
            int totalMinutes = Mathf.FloorToInt(WrapPositive((wrapped / TicksPerDay) * 1440f + 360f, 1440f));
            hour = (totalMinutes / 60) % 24;
            minute = totalMinutes % 60;
        }

        internal static bool IsNightClockIcon(float tick)
        {
            int t = Mathf.FloorToInt(WrapTick(tick));
            return t >= 12600 && t < 23400;
        }

        internal static DemoSkySample SampleSky(float tick)
        {
            float wrapped = WrapTick(tick);
            float angle = (wrapped / TicksPerDay) * (Mathf.PI * 2f);
            float elevRad = CulminationAltitudeDeg * Mathf.Deg2Rad;

            // McRemote 右手系（+X 東, +Y 上, +Z 南）で東昇・南中55°・西没の軌道を定義する。
            float rawX = Mathf.Cos(angle);
            float rawY = Mathf.Sin(angle);
            Vector3 mcSunDir = new Vector3(
                rawX,
                rawY * Mathf.Sin(elevRad),
                rawY * Mathf.Cos(elevRad)).normalized;
            Vector3 mcMoonDir = -mcSunDir;
            Vector3 mcOrbitPoleUp = new Vector3(0f, Mathf.Cos(elevRad), -Mathf.Sin(elevRad)).normalized;

            Vector3 unitySunDir = DemoCoordinates.McToUnityDir(mcSunDir);
            Vector3 unityMoonDir = DemoCoordinates.McToUnityDir(mcMoonDir);
            Vector3 unityOrbitPoleUp = DemoCoordinates.McToUnityDir(mcOrbitPoleUp);

            float sunY = mcSunDir.y;
            float dayFactor = SmoothStep(-0.08f, 0.24f, sunY);
            float nightFactor = 1f - SmoothStep(-0.22f, 0.08f, sunY);
            float twilightFactor = Mathf.Pow(1f - Mathf.Clamp01(Mathf.Abs(sunY) / 0.28f), 1.3f);

            // 太陽/月が地平線付近でも影の引き延びやアクネを抑えるため、最小仰角を確保する。
            Vector3 mcActive = sunY >= -0.02f ? mcSunDir : mcMoonDir;
            Vector3 mcLightClamped = new Vector3(mcActive.x, Mathf.Max(mcActive.y, 0.24f), mcActive.z).normalized;
            Vector3 unityLightDir = DemoCoordinates.McToUnityDir(mcLightClamped);

            // Gamma カラースペース（Built-in RP）前提の空色・太陽光・月光・環境光・夜間発光。
            Color nightSky = new Color(0.04f, 0.06f, 0.14f);
            Color daySky = new Color(0.54f, 0.76f, 0.97f);
            Color duskSky = new Color(0.88f, 0.49f, 0.30f);
            Color skyColor = Color.Lerp(Color.Lerp(nightSky, daySky, dayFactor), duskSky, twilightFactor * 0.78f);

            Color dayLight = new Color(1.00f, 0.98f, 0.94f);
            Color duskLight = new Color(1.00f, 0.64f, 0.36f);
            Color moonLight = new Color(0.58f, 0.72f, 0.98f);
            Color lightColor = sunY >= -0.02f
                ? Color.Lerp(dayLight, duskLight, twilightFactor * 0.85f)
                : Color.Lerp(duskLight, moonLight, SmoothStep(-0.02f, -0.18f, sunY));

            float lightIntensity = Mathf.Lerp(0.26f, 1.08f, dayFactor) + twilightFactor * 0.10f;
            float shadowStrength = Mathf.Lerp(0.56f, 0.82f, dayFactor);

            Color ambientSky = Color.Lerp(
                Color.Lerp(new Color(0.15f, 0.19f, 0.30f), new Color(0.56f, 0.65f, 0.78f), dayFactor),
                new Color(0.64f, 0.44f, 0.34f),
                twilightFactor * 0.60f);
            Color ambientEquator = Color.Lerp(
                Color.Lerp(new Color(0.12f, 0.15f, 0.23f), new Color(0.46f, 0.50f, 0.56f), dayFactor),
                new Color(0.58f, 0.38f, 0.28f),
                twilightFactor * 0.65f);
            Color ambientGround = Color.Lerp(
                Color.Lerp(new Color(0.08f, 0.09f, 0.13f), new Color(0.26f, 0.28f, 0.24f), dayFactor),
                new Color(0.22f, 0.18f, 0.16f),
                twilightFactor * 0.50f);

            float reflectionIntensity = Mathf.Lerp(0.18f, 0.85f, dayFactor);
            float lanternEmissionScale = Mathf.Lerp(0.12f, 0.95f, nightFactor);
            float pointLightIntensity = 1.65f * nightFactor;

            return new DemoSkySample(
                mcSunDir,
                mcMoonDir,
                unitySunDir,
                unityMoonDir,
                unityLightDir,
                unityOrbitPoleUp,
                dayFactor,
                nightFactor,
                twilightFactor,
                skyColor,
                lightColor,
                lightIntensity,
                shadowStrength,
                ambientSky,
                ambientEquator,
                ambientGround,
                reflectionIntensity,
                lanternEmissionScale,
                pointLightIntensity);
        }

        internal static Vector3 SafeUp(Vector3 forward, Vector3 preferredUp)
        {
            if (Vector3.Cross(forward, preferredUp).sqrMagnitude >= 1e-4f)
            {
                return preferredUp;
            }
            return Mathf.Abs(forward.y) < 0.9f ? Vector3.up : Vector3.right;
        }

        internal static Quaternion DirectionalLightRotation(in DemoSkySample sample)
        {
            Vector3 forward = -sample.UnityLightDir;
            return Quaternion.LookRotation(forward, SafeUp(forward, sample.UnityOrbitPoleUp));
        }

        private static float WrapPositive(float value, float period)
        {
            float r = value % period;
            if (r < 0f) r += period;
            if (r >= period) r = 0f;
            return r;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
