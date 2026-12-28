using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>한 사람이 나온 사진을 모두 모아 보는 화면. '같이 찍은 사진 보기' 버튼으로 들어온다.</summary>
    public class PersonPhotosScreen : UIScreen
    {
        readonly Person m_Person;
        TextMeshProUGUI m_Title;
        RectTransform m_Content;

        public PersonPhotosScreen(Person person) { m_Person = person; }

        /// <summary>이 화면을 여는 버튼. 얼굴을 눌렀을 때의 창과 사람 정보 화면에서 같이 쓴다.</summary>
        public static Button OpenButton(Transform parent, Person person, System.Action beforeOpen = null)
        {
            int count = DataStore.PhotosOf(person.id).Count;
            return UIKit.Button(parent, $"같이 찍은 사진 보기 ({count}장)", Theme.Primary, Color.white, () =>
            {
                beforeOpen?.Invoke();
                AppController.Instance.Push(new PersonPhotosScreen(person));
            }, Theme.BigButtonHeight, Theme.LargeSize, name: "PhotosButton");
        }

        protected override void Build()
        {
            var top = UIKit.Box(Root, Color.white, null, "TopBar");
            top.raycastTarget = true;
            UIKit.DockTop(top.rectTransform, Theme.TopBarHeight);
            UIKit.HStack(top, 12, 8, 40, 22, 22);
            UIKit.TextButton(top.transform, "← 뒤로", Theme.Text, () => App.Back(), 250, Theme.LargeSize);
            m_Title = UIKit.Label(top.transform, "", Theme.LargeSize, Theme.Text, true, TextAlignmentOptions.Right);
            m_Title.textWrappingMode = TextWrappingModes.NoWrap;
            m_Title.overflowMode = TextOverflowModes.Ellipsis;
            UIKit.Size(m_Title, flexW: 1);
            var line = UIKit.Box(top.transform, Theme.Line, null, "Line");
            line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UIKit.DockBottom(line.rectTransform, 3);

            var scroll = UIKit.Scroll(Root, out m_Content, 28, (int)Theme.Pad);
            UIKit.Stretch((RectTransform)scroll.transform, 0, Theme.TopBarHeight, 0, 0);
        }

        public override void OnShow()
        {
            // 사진 화면에서 이 사람을 지우고 돌아온 경우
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
            m_Title.text = m_Person.name;

            var photos = DataStore.PhotosOf(m_Person.id);
            UIKit.Label(m_Content, photos.Count > 0 ? $"같이 찍은 사진 {photos.Count}장" : "같이 찍은 사진이 없어요.",
                Theme.LargeSize, Theme.Text, true);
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
                frame.gameObject.AddComponent<Button>().onClick.AddListener(() => App.Push(new PhotoScreen(photo, m_Person.id)));
                var mask = UIKit.Stretch(UIKit.Node("Mask", frame.transform), 12, 12, 12, 12);
                mask.gameObject.AddComponent<RectMask2D>();
                var pic = UIKit.Picture(mask, TextureCache.Get(photo.thumbFile));
                UIKit.Stretch(pic.rectTransform);
                UIKit.Cover(pic, 1f);
            }
        }
    }
}
