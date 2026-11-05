using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using LSL4Unity.Utils.Components;
using LSL4Unity.Utils.Diagnostics;

namespace LSL4Unity.Samples.Tutorial.EditorTools
{
    /// <summary>
    /// One-shot builder that populates the active scene with everything the
    /// tutorial expects: a sender (sine + outlet), a receiver, a cube driven
    /// by the receiver, a marker outlet driven by the keyboard, the HUD, and
    /// four narration text panels.
    /// </summary>
    public static class TutorialSceneBuilder
    {
        [MenuItem("LSL/Tutorial/Build Tutorial Scene")]
        public static void Build()
        {
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build LSL Tutorial Scene");

            // 1. Sender: SineWaveSource + FloatOutletSender on one GO.
            var senderGo = NewGO("Sender — TutorialSine");
            var sine = Undo.AddComponent<SineWaveSource>(senderGo);
            var sender = Undo.AddComponent<FloatOutletSender>(senderGo);
            sender.StreamName = "TutorialSine";
            sender.StreamType = "Demo";
            sender.channelNames.Clear();
            sender.channelNames.Add("Sine");
            sender.sampleSourceBehaviour = sine;

            // 2. Receiver: FloatInletReceiver listening for the same stream.
            var receiverGo = NewGO("Receiver — TutorialSine");
            var receiver = Undo.AddComponent<FloatInletReceiver>(receiverGo);
            receiver.StreamName = "TutorialSine";
            receiver.StreamType = "Demo";

            // 3. Cube driven by the receiver.
            var cubeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeGo.name = "Driven Cube";
            Undo.RegisterCreatedObjectUndo(cubeGo, "Cube");
            var driver = Undo.AddComponent<MoveCubeOnSample>(cubeGo);
            UnityEventTools.AddPersistentListener(receiver.OnSample,
                new UnityAction<float[], double>(driver.OnSample));

            // 4. Marker outlet + dual-pattern example sender.
            // Add the guide first so it sits above MarkerOutlet in the inspector.
            var markerGo = NewGO("Markers — Space key");
            Undo.AddComponent<MarkerOutletGuide>(markerGo);
            var markerOutlet = Undo.AddComponent<MarkerOutlet>(markerGo);
            markerOutlet.StreamName = "TutorialMarkers";
            markerOutlet.StreamType = "Markers";
            Undo.AddComponent<MarkerExample>(markerGo);

            // 5. HUD on its own GO (visible immediately).
            var hudGo = NewGO("LSL Stream HUD");
            var hud = Undo.AddComponent<LSLStreamHud>(hudGo);
            hud.startVisible = true;

            // 6. Four narration panels in front of the camera.
            CreateNarrationPanel("Step 1 — Welcome",
                "This scene demonstrates LSL inside Unity. A sine wave is " +
                "streamed out, picked up by a receiver, and used to move the cube.",
                position: new Vector3(-3f, 1.5f, 4f));
            CreateNarrationPanel("Step 2 — Press F8",
                "Toggle the on-screen HUD with F8 (configurable on the LSL Stream HUD GameObject).",
                position: new Vector3(-1f, 1.5f, 4f));
            CreateNarrationPanel("Step 3 — Inspect the receiver",
                "Select 'Receiver — TutorialSine' in the Hierarchy. Note its " +
                "StreamName + StreamType match the sender, and its OnSample " +
                "event drives the cube.",
                position: new Vector3(1f, 1.5f, 4f));
            CreateNarrationPanel("Step 4 — Send a marker",
                "Press Space to fire MarkerOutlet.SendMarker. Open " +
                "Scripts/MarkerExample.cs to see two ways to call it: " +
                "keypress and FireMarker(string) from any other script or UnityEvent.",
                position: new Vector3(3f, 1.5f, 4f));

            Undo.CollapseUndoOperations(undoGroup);

            Selection.activeGameObject = receiverGo;
            EditorGUIUtility.PingObject(receiverGo);

            Debug.Log("LSL Tutorial: scene populated. Press Play. F8 toggles HUD; Space sends a marker.");
        }

        private static GameObject NewGO(string name)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, name);
            return go;
        }

        private static void CreateNarrationPanel(string title, string body, Vector3 position)
        {
            // Tutorial uses Unity's built-in TextMesh (3D) to avoid forcing TMP
            // as a hard package dependency. Looks plainer than TMP but works
            // out-of-the-box.
            var holder = NewGO(title);
            holder.transform.position = position;
            holder.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var titleGo = new GameObject("Title");
            Undo.RegisterCreatedObjectUndo(titleGo, "Title");
            titleGo.transform.SetParent(holder.transform, false);
            titleGo.transform.localPosition = new Vector3(0, 0.25f, 0);
            var titleMesh = titleGo.AddComponent<TextMesh>();
            titleMesh.text = title;
            titleMesh.fontSize = 32;
            titleMesh.characterSize = 0.05f;
            titleMesh.anchor = TextAnchor.MiddleCenter;

            var bodyGo = new GameObject("Body");
            Undo.RegisterCreatedObjectUndo(bodyGo, "Body");
            bodyGo.transform.SetParent(holder.transform, false);
            bodyGo.transform.localPosition = Vector3.zero;
            var bodyMesh = bodyGo.AddComponent<TextMesh>();
            bodyMesh.text = WordWrap(body, 28);
            bodyMesh.fontSize = 22;
            bodyMesh.characterSize = 0.04f;
            bodyMesh.anchor = TextAnchor.UpperCenter;
        }

        private static string WordWrap(string text, int maxCharsPerLine)
        {
            var words = text.Split(' ');
            var sb = new System.Text.StringBuilder();
            int lineLen = 0;
            foreach (var w in words)
            {
                if (lineLen + w.Length > maxCharsPerLine)
                {
                    sb.Append('\n');
                    lineLen = 0;
                }
                else if (lineLen > 0)
                {
                    sb.Append(' ');
                    lineLen++;
                }
                sb.Append(w);
                lineLen += w.Length;
            }
            return sb.ToString();
        }
    }
}
