using System.Collections.Generic;
using Hackathon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    public sealed class GameLogTests
    {
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            foreach (ScriptableObject createdObject in _createdObjects)
            {
                if (createdObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObject);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Info_DisabledCategoryDoesNotLog()
        {
            DebugLogConfig config = CreateConfig(LogCategory.None);
            GameLog.Configure(config);

            GameLog.Info(LogCategory.Core, "disabled-info-should-not-log");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Info_EnabledCategoryLogsMessage()
        {
            DebugLogConfig config = CreateConfig(LogCategory.Core);
            GameLog.Configure(config);
            LogAssert.Expect(LogType.Log, "enabled-info-should-log");

            GameLog.Info(LogCategory.Core, "enabled-info-should-log");
        }

        [Test]
        public void Warn_AlwaysLogsWhenCategoryIsDisabled()
        {
            DebugLogConfig config = CreateConfig(LogCategory.None);
            GameLog.Configure(config);
            LogAssert.Expect(LogType.Warning, "warning-is-never-filtered");

            GameLog.Warn(LogCategory.Core, "warning-is-never-filtered");
        }

        [Test]
        public void Error_AlwaysLogsWhenCategoryIsDisabled()
        {
            DebugLogConfig config = CreateConfig(LogCategory.None);
            GameLog.Configure(config);
            LogAssert.Expect(LogType.Error, "error-is-never-filtered");

            GameLog.Error(LogCategory.Core, "error-is-never-filtered");
        }

        [Test]
        public void ConfigureNull_ClearsFilteringAndRestoresUnconfiguredInfoLogging()
        {
            DebugLogConfig disabledConfig = CreateConfig(LogCategory.None);
            GameLog.Configure(disabledConfig);
            GameLog.Info(LogCategory.Core, "filtered-before-reset");
            LogAssert.NoUnexpectedReceived();

            GameLog.Configure(null);
            LogAssert.Expect(LogType.Log, "unfiltered-after-reset");

            GameLog.Info(LogCategory.Core, "unfiltered-after-reset");
        }

        private DebugLogConfig CreateConfig(LogCategory enabledCategories)
        {
            DebugLogConfig config = ScriptableObject.CreateInstance<DebugLogConfig>();
            _createdObjects.Add(config);

            SerializedObject serializedConfig = new SerializedObject(config);
            serializedConfig.Update();
            serializedConfig.FindProperty("_enabledCategories").intValue = (int)enabledCategories;
            serializedConfig.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }
    }
}
