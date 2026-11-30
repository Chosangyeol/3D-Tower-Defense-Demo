using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>설치물에 생긴 문제의 종류.</summary>
    public enum StructureWarning
    {
        NoPower,  // 마력이 닿지 않아 멈춤
        Unlinked, // 마력이 이어지지 않은 마력탑
        NoNode    // 주변에 셀 자원 노드가 없음
    }

    /// <summary>
    /// 설치물의 문제를 알리는 둥근 아이콘. 마력 없음은 번개, 연결 안 됨은 끊긴 고리, 노드 없음은 빗금 친 마름모다.
    /// 색은 테마의 글자 색이며, 노드 없음은 자원의 색을 따른다.
    /// </summary>
    public class WarningIcon : VisualElement
    {
        private StructureWarning kind;

        public WarningIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("marker__icon");
            generateVisualContent += Draw;
            // 테마의 색이 정해지면 다시 그린다
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        public StructureWarning Kind => kind;

        /// <param name="color">노드 없음에 쓰는 자원의 색. 다른 종류는 테마의 색을 쓴다</param>
        public void Set(StructureWarning warning, Color color = default)
        {
            kind = warning;
            EnableInClassList("marker__icon--power", warning == StructureWarning.NoPower);
            EnableInClassList("marker__icon--unlinked", warning == StructureWarning.Unlinked);
            if (warning == StructureWarning.NoNode)
            {
                style.color = color;
                style.borderTopColor = style.borderBottomColor = color;
                style.borderLeftColor = style.borderRightColor = color;
            }
            else
            {
                style.color = StyleKeyword.Null;
                style.borderTopColor = style.borderBottomColor = StyleKeyword.Null;
                style.borderLeftColor = style.borderRightColor = StyleKeyword.Null;
            }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect area = contentRect;
            if (area.width <= 0f) return;

            Painter2D painter = context.painter2D;
            Color color = resolvedStyle.color;
            painter.fillColor = color;
            painter.strokeColor = color;
            painter.lineWidth = area.width * 0.11f;
            painter.lineCap = LineCap.Round;

            if (kind == StructureWarning.NoPower)
            {
                painter.BeginPath();
                painter.MoveTo(At(area, 0.58f, 0.10f));
                painter.LineTo(At(area, 0.26f, 0.56f));
                painter.LineTo(At(area, 0.47f, 0.56f));
                painter.LineTo(At(area, 0.40f, 0.90f));
                painter.LineTo(At(area, 0.74f, 0.42f));
                painter.LineTo(At(area, 0.52f, 0.42f));
                painter.ClosePath();
                painter.Fill();
                return;
            }
            if (kind == StructureWarning.Unlinked)
            {
                float radius = area.width * 0.19f;
                // 서로 마주 보는 쪽이 열린 두 고리
                painter.BeginPath();
                painter.Arc(At(area, 0.34f, 0.66f), radius, 0f, 270f);
                painter.Stroke();
                painter.BeginPath();
                painter.Arc(At(area, 0.66f, 0.34f), radius, 180f, 450f);
                painter.Stroke();
                return;
            }
            painter.BeginPath();
            painter.MoveTo(At(area, 0.5f, 0.16f));
            painter.LineTo(At(area, 0.84f, 0.5f));
            painter.LineTo(At(area, 0.5f, 0.84f));
            painter.LineTo(At(area, 0.16f, 0.5f));
            painter.ClosePath();
            painter.Stroke();
            painter.BeginPath();
            painter.MoveTo(At(area, 0.18f, 0.82f));
            painter.LineTo(At(area, 0.82f, 0.18f));
            painter.Stroke();
        }

        private static Vector2 At(Rect area, float x, float y)
        {
            return new Vector2(area.x + area.width * x, area.y + area.height * y);
        }
    }
}
