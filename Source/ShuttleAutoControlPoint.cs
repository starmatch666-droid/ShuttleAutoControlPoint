using System.Collections.Generic;
using UnityEngine;

namespace ShuttleAutoControlPoint
{
    public class ModuleShuttleAutoControlPoint : PartModule
    {
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "自动切换控制点")]
        [UI_Toggle(disabledText = "关闭", enabledText = "开启")]
        public bool autoSwitchEnabled = true;

        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "熄火自动回正")]
        [UI_Toggle(disabledText = "关闭", enabledText = "开启")]
        public bool autoRevertOnCutoff = true;

        [KSPField(isPersistant = false, guiActive = true, guiActiveEditor = false, guiName = "飞控自动状态")]
        public string statusText = "待机 (前进)";

        [KSPField]
        public string angledControlPointName = "angled";

        [KSPField]
        public string defaultControlPointName = "default";

        [KSPField]
        public float enterAngledDeg = 7.5f;

        [KSPField]
        public float exitAngledDeg = 3.5f;

        [KSPField]
        public float cutoffRevertDelay = 2.0f;

        private ModuleCommand cmd;
        private ControlPoint defaultCp;
        private ControlPoint angledCp;

        private readonly List<ModuleEngines> cachedEngines = new List<ModuleEngines>();
        private Vessel cachedVessel;
        private int cachedPartCount = -1;

        private float enterTimer;
        private float exitTimer;
        private float cutoffTimer;

        [KSPAction("切换自动控制点")]
        public void ToggleAutoSwitchAction(KSPActionParam param)
        {
            autoSwitchEnabled = !autoSwitchEnabled;
            ResetTimers();
            string stateText = autoSwitchEnabled ? "已开启" : "已关闭";
            ScreenMessages.PostScreenMessage(
                $"[航天飞机飞控] 自动切换控制点：{stateText}",
                3.0f,
                ScreenMessageStyle.UPPER_CENTER);
        }

        public override void OnStart(StartState state)
        {
            base.OnStart(state);
            ResolveControlPoints();
            if (HighLogic.LoadedSceneIsFlight && vessel != null)
            {
                RefreshEngineCache();
            }
        }

        private void ResolveControlPoints()
        {
            if (part == null)
                return;

            if (cmd == null)
                cmd = part.FindModuleImplementing<ModuleCommand>();

            if (cmd == null || cmd.controlPoints == null || cmd.controlPoints.Count == 0)
                return;

            if (defaultCp == null)
            {
                defaultCp = cmd.GetControlPoint(defaultControlPointName);
                if (defaultCp == null)
                    defaultCp = cmd.GetControlPoint("default");
                if (defaultCp == null && cmd.controlPoints.Count > 0)
                    defaultCp = cmd.controlPoints.At(0);
            }

            if (angledCp == null)
            {
                angledCp = cmd.GetControlPoint(angledControlPointName);
                if (angledCp == null)
                {
                    for (int i = 0; i < cmd.controlPoints.Count; i++)
                    {
                        ControlPoint cp = cmd.controlPoints.At(i);
                        if (cp != null && (defaultCp == null || cp.name != defaultCp.name) && cp.orientation.sqrMagnitude > 1f)
                        {
                            angledCp = cp;
                            break;
                        }
                    }
                }
            }
        }

        private void RefreshEngineCache()
        {
            cachedEngines.Clear();
            cachedVessel = vessel;
            cachedPartCount = vessel != null && vessel.parts != null ? vessel.parts.Count : -1;

            if (vessel == null || vessel.parts == null)
                return;

            for (int i = 0; i < vessel.parts.Count; i++)
            {
                Part p = vessel.parts[i];
                if (p == null || p.Modules == null)
                    continue;

                List<ModuleEngines> engines = p.FindModulesImplementing<ModuleEngines>();
                if (engines == null)
                    continue;

                for (int j = 0; j < engines.Count; j++)
                {
                    ModuleEngines eng = engines[j];
                    if (eng != null)
                        cachedEngines.Add(eng);
                }
            }
        }

        private void ResetTimers()
        {
            enterTimer = 0f;
            exitTimer = 0f;
            cutoffTimer = 0f;
        }

        private void SwitchControlPoint(ModuleCommand targetCmd, ControlPoint target, string msg)
        {
            targetCmd.SetControlPoint(target.name);
            Debug.Log($"[ShuttleAutoControlPoint] {msg} (cp={target.name})");
            ScreenMessages.PostScreenMessage(
                $"[航天飞机飞控] {msg}",
                4.0f,
                ScreenMessageStyle.UPPER_CENTER);
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || part == null)
                return;

            if (!autoSwitchEnabled)
            {
                statusText = "已关闭";
                ResetTimers();
                return;
            }

            if (cmd == null || defaultCp == null || angledCp == null || defaultCp.transform == null || angledCp.transform == null)
            {
                ResolveControlPoints();
                if (cmd == null || defaultCp == null || angledCp == null || defaultCp.transform == null || angledCp.transform == null)
                {
                    statusText = "无可用偏置控制点";
                    ResetTimers();
                    return;
                }
            }

            if (vessel.GetReferenceTransformPart() != part)
            {
                statusText = "非当前主控";
                ResetTimers();
                return;
            }

            if (vessel != cachedVessel || (vessel.parts != null && vessel.parts.Count != cachedPartCount))
            {
                RefreshEngineCache();
            }

            Vector3 defaultUp = defaultCp.transform.up;
            Vector3 angledUp = angledCp.transform.up;

            Vector3 netThrust = Vector3.zero;
            float totalThrust = 0f;

            for (int i = 0; i < cachedEngines.Count; i++)
            {
                ModuleEngines eng = cachedEngines[i];
                if (eng == null || !eng.isOperational || !eng.EngineIgnited || eng.flameout || eng.finalThrust < 0.5f)
                    continue;

                if (eng.thrustTransforms == null || eng.thrustTransforms.Count == 0)
                    continue;

                Vector3 engDirSum = Vector3.zero;
                for (int j = 0; j < eng.thrustTransforms.Count; j++)
                {
                    Transform t = eng.thrustTransforms[j];
                    if (t != null)
                        engDirSum += -t.forward;
                }

                if (engDirSum.sqrMagnitude < 1e-6f)
                    continue;

                Vector3 engDir = engDirSum.normalized;
                if (Vector3.Dot(engDir, defaultUp) < 0.5f)
                    continue;

                netThrust += engDir * eng.finalThrust;
                totalThrust += eng.finalThrust;
            }

            float dt = TimeWarp.fixedDeltaTime;
            bool isAngled = cmd.ActiveControlPointName == angledCp.name;

            if (totalThrust < 0.5f)
            {
                enterTimer = 0f;
                exitTimer = 0f;

                if (isAngled && autoRevertOnCutoff)
                {
                    cutoffTimer += dt;
                    statusText = $"熄火待回正 ({Mathf.Max(0f, cutoffRevertDelay - cutoffTimer):F1}s)";
                    if (cutoffTimer >= cutoffRevertDelay)
                    {
                        SwitchControlPoint(cmd, defaultCp, "主推力熄火，已自动切回前进控制点");
                        cutoffTimer = 0f;
                    }
                }
                else
                {
                    cutoffTimer = 0f;
                    statusText = isAngled ? $"无推力 (保持 {angledCp.displayName}°)" : "无推力 (前进)";
                }
                return;
            }

            cutoffTimer = 0f;
            Vector3 thrustDir = netThrust.normalized;
            float degFromDefault = Vector3.Angle(thrustDir, defaultUp);
            float degFromAngled = Vector3.Angle(thrustDir, angledUp);

            if (!isAngled)
            {
                exitTimer = 0f;
                if (degFromDefault >= enterAngledDeg && degFromAngled + 1.0f < degFromDefault)
                {
                    enterTimer += dt;
                    if (enterTimer >= 0.15f)
                    {
                        SwitchControlPoint(cmd, angledCp, $"检测到推力偏角 {degFromDefault:F1}°，已自动切至 {angledCp.displayName}° 控制点");
                        enterTimer = 0f;
                    }
                }
                else
                {
                    enterTimer = 0f;
                }
                statusText = $"前进 | 推力偏角 {degFromDefault:F1}°";
            }
            else
            {
                enterTimer = 0f;
                if (degFromDefault <= exitAngledDeg && degFromDefault + 1.0f < degFromAngled)
                {
                    exitTimer += dt;
                    if (exitTimer >= 0.30f)
                    {
                        SwitchControlPoint(cmd, defaultCp, $"推力已回正 ({degFromDefault:F1}°)，已自动切回前进控制点");
                        exitTimer = 0f;
                    }
                }
                else
                {
                    exitTimer = 0f;
                }
                statusText = $"{angledCp.displayName}° | 推力偏角 {degFromDefault:F1}°";
            }
        }
    }
}
