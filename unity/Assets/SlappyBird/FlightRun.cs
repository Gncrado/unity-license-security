using UnityEngine;

namespace SlappyBird
{
    internal sealed class FlightRun
    {
        private const float Height = 480f;
        private const float PilotX = 208f;
        private const float PilotRadius = 16f;
        private const float GateWidth = 72f;
        private const float GateSpacing = 282f;
        private const float GapHalfHeight = 86f;
        private const float ScrollSpeed = 220f;

        private static readonly Color Sky = new Color32(25, 32, 56, 255);
        private static readonly Color GateBody = new Color32(116, 77, 186, 255);
        private static readonly Color GateEdge = new Color32(174, 137, 242, 255);

        private readonly RectTransform pilot;
        private readonly Gate[] gates = new Gate[4];
        private float pilotY;
        private float velocity;

        public int Score { get; private set; }

        public FlightRun(RectTransform arena)
        {
            Ui.Fill(arena, Sky);
            var grid = new Color32(42, 52, 80, 255);
            for (int column = 1; column < 11; column++)
            {
                Ui.Fill(Ui.Rect(arena, "Vertical grid line", column * 80, 0, 1, Height), grid);
            }
            for (int row = 1; row < 6; row++)
            {
                Ui.Fill(Ui.Rect(arena, "Horizontal grid line", 0, row * 80, 880, 1), grid);
            }

            for (int index = 0; index < gates.Length; index++)
            {
                gates[index] = new Gate(arena);
            }

            pilot = Ui.Rect(arena, "Pilot", PilotX, Height / 2f, 40, 40);
            pilot.pivot = new Vector2(0.5f, 0.5f);
            RectTransform wing = Ui.Rect(pilot, "Wing", 0, 17, 30, 13);
            Ui.Fill(wing, new Color32(115, 163, 108, 255));
            RectTransform body = Ui.Rect(pilot, "Diamond body", 20, 20, 25, 25);
            body.pivot = new Vector2(0.5f, 0.5f);
            body.localRotation = Quaternion.Euler(0, 0, 45);
            Ui.Fill(body, new Color32(201, 248, 150, 255));
            Ui.Fill(Ui.Rect(pilot, "Window", 23, 14, 6, 6), Sky);
        }

        public void Reset()
        {
            Score = 0;
            velocity = 0f;
            pilotY = Height / 2f;
            UpdatePilot();

            for (int index = 0; index < gates.Length; index++)
            {
                float gapCenter = index == 0 ? Height / 2f : Random.Range(160f, 320f);
                gates[index].Place(585f + index * GateSpacing, gapCenter);
            }
        }

        public void Flap() => velocity = -370f;

        public bool Tick(float elapsed)
        {
            velocity += 1050f * elapsed;
            pilotY += velocity * elapsed;
            UpdatePilot();

            if (pilotY - PilotRadius <= 0f || pilotY + PilotRadius >= Height)
            {
                return false;
            }

            foreach (Gate gate in gates)
            {
                gate.Move(ScrollSpeed * elapsed);
                if (gate.Hits(PilotX, pilotY))
                {
                    return false;
                }

                if (!gate.Passed && gate.Right < PilotX - PilotRadius)
                {
                    gate.Passed = true;
                    Score++;
                }

                if (gate.Right < 0f)
                {
                    gate.Place(gate.Left + gates.Length * GateSpacing, Random.Range(160f, 320f));
                }
            }
            return true;
        }

        private void UpdatePilot()
        {
            pilot.anchoredPosition = new Vector2(PilotX, -pilotY);
            pilot.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(-velocity / 24f, -27f, 23f));
        }

        private sealed class Gate
        {
            private readonly RectTransform top;
            private readonly RectTransform bottom;
            private readonly RectTransform topLip;
            private readonly RectTransform bottomStripe;
            private float gapCenter;

            public bool Passed { get; set; }
            public float Left { get; private set; }
            public float Right => Left + GateWidth;

            public Gate(Transform arena)
            {
                top = Ui.Rect(arena, "Top gate", 0, 0, GateWidth, 0);
                bottom = Ui.Rect(arena, "Bottom gate", 0, 0, GateWidth, 0);
                Ui.Fill(top, GateBody);
                Ui.Fill(bottom, GateBody);
                topLip = Ui.Rect(top, "Opening edge", 0, 0, GateWidth, 8);
                RectTransform bottomLip = Ui.Rect(bottom, "Opening edge", 0, 0, GateWidth, 8);
                Ui.Fill(topLip, GateEdge);
                Ui.Fill(bottomLip, GateEdge);
                bottomStripe = Ui.Rect(bottom, "Outer edge", 0, 8, 6, 0);
                Ui.Fill(bottomStripe, new Color32(133, 95, 208, 255));
            }

            public void Place(float left, float center)
            {
                Left = left;
                gapCenter = center;
                Passed = false;
                float topHeight = gapCenter - GapHalfHeight;
                top.sizeDelta = new Vector2(GateWidth, topHeight);
                topLip.anchoredPosition = new Vector2(0, 8f - topHeight);
                float bottomHeight = Height - gapCenter - GapHalfHeight;
                bottom.sizeDelta = new Vector2(GateWidth, bottomHeight);
                bottomStripe.sizeDelta = new Vector2(6f, bottomHeight - 8f);
                UpdatePosition();
            }

            public void Move(float distance)
            {
                Left -= distance;
                UpdatePosition();
            }

            public bool Hits(float x, float y)
            {
                float horizontalDistance = x - Mathf.Clamp(x, Left, Right);
                float edgeDistance = Mathf.Max(0f, GapHalfHeight - Mathf.Abs(y - gapCenter));
                return horizontalDistance * horizontalDistance + edgeDistance * edgeDistance
                    < PilotRadius * PilotRadius;
            }

            private void UpdatePosition()
            {
                top.anchoredPosition = new Vector2(Left, 0f);
                bottom.anchoredPosition = new Vector2(Left, -gapCenter - GapHalfHeight);
            }
        }
    }
}
