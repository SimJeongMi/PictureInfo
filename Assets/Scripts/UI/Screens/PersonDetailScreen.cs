using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>한 사람의 정보: 큰 얼굴, 이름, 관계, 전화 걸기, 메모, 함께 찍은 사진.</summary>
    public class PersonDetailScreen : UIScreen
    {
        readonly Person m_Person;
        RectTransform m_Content;

        public PersonDetailScreen(Person person) { m_Person = person; }

        protected override void Build()
        {
            var top = UIKit.Box(Root, Color.white, null, "TopBar");
            top.raycastTarget = true;
            UIKit.DockTop(top.rectTransform, Theme.TopBarHeight);
            UIKit.HStack(top, 12, 8, 28, 22, 22);
            UIKit.TextButton(top.transform, "← 뒤로", Theme.Text, () => App.Back(), 250, Theme.LargeSize);
            UIKit.Flex(top.transform);
            var edit = UIKit.Button(top.transform, "편집", Theme.PrimarySoft, Theme.Primary,
                () => App.Push(new PersonEditScreen(m_Person)), -1, Theme.LargeSize);
            UIKit.Size(edit, width: 240, flexH: 1);
            var line = UIKit.Box(top.transform, Theme.Line, null, "Line");
            line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UIKit.DockBottom(line.rectTransform, 3);

            var scroll = UIKit.Scroll(Root, out m_Content, 28, (int)Theme.Pad);
            UIKit.Stretch((RectTransform)scroll.transform, 0, Theme.TopBarHeight, 0, 0);
        }

        public override void OnShow()
        {
            // '편집'에서 이 사람을 지우고 돌아온 경우
            if (!DataStore.Db.people.Contains(m_Person))
            {
                App.Pop();
                return;
            }
            App.SetBackground(Theme.Bg, Color.white, Theme.Bg); // 위 막대가 흰색
            Rebuild();
        }

        void Rebuild()
        {
            UIKit.DestroyChildren(m_Content);
            var p = m_Person;

            var faceRow = UIKit.Row(m_Content, 0, "FaceRow");
            faceRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            UIKit.Avatar(faceRow, TextureCache.Get(p.thumbFile), p.name, 360);

            UIKit.Label(m_Content, p.name, 88, Theme.Text, true, TextAlignmentOptions.Center);
            if (!string.IsNullOrEmpty(p.relation))
                UIKit.Label(m_Content, p.relation, Theme.LargeSize, Theme.SubText, false, TextAlignmentOptions.Center);

            if (!string.IsNullOrEmpty(p.phone))
            {
                var card = UIKit.Card(m_Content, Color.white, 1.6f, "PhoneCard");
                UIKit.VStack(card, 24, 36, 36, 36, 36);
                UIKit.Label(card.transform, p.phone, Theme.TitleSize, Theme.Text, true, TextAlignmentOptions.Center);
                UIKit.Button(card.transform, "전화 걸기", Theme.Call, Color.white, () => App.CallPhone(p.phone),
                    Theme.BigButtonHeight, Theme.LargeSize);
            }
            else
            {
                UIKit.Label(m_Content, "전화번호가 없어요. 위의 '편집'에서 넣을 수 있어요.",
                    Theme.SmallSize, Theme.SubText, false, TextAlignmentOptions.Center);
            }

            if (!string.IsNullOrEmpty(p.memo))
            {
                var memo = UIKit.Card(m_Content, Color.white, 1.6f, "MemoCard");
                UIKit.VStack(memo, 14, 40, 40, 32, 36);
                UIKit.Label(memo.transform, "메모", Theme.BodySize, Theme.Primary, true);
                UIKit.Label(memo.transform, p.memo, Theme.BodySize, Theme.Text, false, TextAlignmentOptions.TopLeft);
            }

            var photos = DataStore.PhotosOf(p.id);
            UIKit.Label(m_Content, $"함께 찍은 사진 {photos.Count}장", Theme.LargeSize, Theme.Text, true);
            if (photos.Count == 0) return;

            float cell = (Theme.ReferenceResolution.x - Theme.Pad * 2 - 24) / 2f;
            var grid = UIKit.Node("Photos", m_Content).gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(cell, cell);
            grid.spacing = new Vector2(24, 24);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            foreach (var ph in photos)
            {
                var photo = ph;
                var frame = UIKit.Card(grid.transform, Color.white, 1.6f, "Photo");
                frame.raycastTarget = true;
                frame.gameObject.AddComponent<Button>().onClick.AddListener(() => App.Push(new PhotoScreen(photo, p.id)));
                var mask = UIKit.Stretch(UIKit.Node("Mask", frame.transform), 12, 12, 12, 12);
                mask.gameObject.AddComponent<RectMask2D>();
                var pic = UIKit.Picture(mask, TextureCache.Get(photo.thumbFile));
                UIKit.Stretch(pic.rectTransform);
                UIKit.Cover(pic, 1f);
            }
        }
    }
}
