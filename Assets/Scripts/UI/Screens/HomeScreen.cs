using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>첫 화면: 아래 탭으로 '사진' 목록과 '사람' 목록을 오간다.</summary>
    public class HomeScreen : UIScreen
    {
        enum Tab { Photos, People }

        const float HeaderHeight = 170;
        const float TabBarHeight = 200;
        const float SearchHeight = 180;

        static Tab s_Tab = Tab.Photos;

        RectTransform m_Body;
        Button m_TabPhotos, m_TabPeople;
        RectTransform m_PeopleList;
        string m_Search = "";
        bool m_ShownWarning;

        static BackupManager Backup => BackupManager.Instance;
        static bool BackupWarning => BackupManager.IsSupported && Backup.State != BackupState.On;

        protected override void Build()
        {
            var header = UIKit.DockTop(UIKit.Node("Header", Root), HeaderHeight);
            var title = UIKit.Label(header, Theme.AppName, Theme.TitleSize + 8, Theme.Text, true);
            UIKit.Stretch(title.rectTransform, Theme.Pad, 0, Theme.Pad, 0);
            if (BackupManager.IsSupported)
            {
                var backup = UIKit.Button(header, "백업", Theme.PrimarySoft, Theme.Primary, () => App.Push(new BackupScreen()), 0, Theme.BodySize);
                var rt = (RectTransform)backup.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0.5f);
                rt.sizeDelta = new Vector2(200, 116);
                rt.anchoredPosition = new Vector2(-Theme.Pad, 0);
                Backup.Changed += OnBackupChanged;
            }

            var tabBar = UIKit.Box(Root, Color.white, null, "TabBar");
            tabBar.raycastTarget = true;
            UIKit.DockBottom(tabBar.rectTransform, TabBarHeight);
            var line = UIKit.Box(tabBar.transform, Theme.Line, null, "Line");
            UIKit.DockTop(line.rectTransform, 3);
            var tabs = UIKit.Stretch(UIKit.Node("Tabs", tabBar.transform), Theme.Pad, 24, Theme.Pad, 24);
            UIKit.HStack(tabs, 28).childForceExpandHeight = true;
            m_TabPhotos = UIKit.Button(tabs, "사진", Theme.Primary, Color.white, () => SwitchTab(Tab.Photos), -1, Theme.LargeSize);
            m_TabPeople = UIKit.Button(tabs, "사람", Theme.Neutral, Theme.Text, () => SwitchTab(Tab.People), -1, Theme.LargeSize);
            UIKit.Size(m_TabPhotos, flexW: 1);
            UIKit.Size(m_TabPeople, flexW: 1);

            m_Body = UIKit.Stretch(UIKit.Node("Body", Root), 0, HeaderHeight, 0, TabBarHeight);
        }

        public override void OnShow()
        {
            App.SetBackground(Theme.Bg, Theme.Bg, Color.white); // 아래 탭 막대가 흰색
            Rebuild();
        }

        public override void Dispose()
        {
            if (Backup) Backup.Changed -= OnBackupChanged;
            base.Dispose();
        }

        // 경고가 생기거나 없어질 때만 다시 그린다 (자동 백업마다 스크롤이 처음으로 돌아가지 않게).
        void OnBackupChanged()
        {
            if (Root.gameObject.activeSelf && m_ShownWarning != BackupWarning) Rebuild();
        }

        void SwitchTab(Tab t)
        {
            if (s_Tab == t) return;
            s_Tab = t;
            Rebuild();
        }

        void Rebuild()
        {
            StyleTab(m_TabPhotos, s_Tab == Tab.Photos);
            StyleTab(m_TabPeople, s_Tab == Tab.People);
            UIKit.DestroyChildren(m_Body);
            m_ShownWarning = BackupWarning;
            if (s_Tab == Tab.Photos) BuildPhotos();
            else BuildPeople();
        }

        static void StyleTab(Button b, bool selected)
        {
            ((Image)b.targetGraphic).color = selected ? Theme.Primary : Theme.Neutral;
            b.GetComponentInChildren<TextMeshProUGUI>().color = selected ? Color.white : Theme.Text;
        }

        // ---------------- 사진 탭 ----------------

        void BuildPhotos()
        {
            var scroll = UIKit.Scroll(m_Body, out var content, 32, (int)Theme.Pad);
            UIKit.Stretch((RectTransform)scroll.transform);

            UIKit.Button(content, "+  사진 추가하기", Theme.Primary, Color.white, App.ImportPhotoFromGallery,
                Theme.BigButtonHeight, Theme.LargeSize);

            var photos = DataStore.PhotosSorted();
            if (photos.Count == 0)
            {
                var empty = UIKit.Label(content,
                    "아직 사진이 없어요.\n\n위의 '사진 추가하기'를 눌러\n친구, 가족과 함께 찍은 사진을\n넣어 보세요.",
                    Theme.BodySize, Theme.SubText, false, TextAlignmentOptions.Center);
                UIKit.Size(empty, 520);
                if (BackupWarning) // 앱을 다시 깐 경우
                    UIKit.Button(content, "백업한 앨범 불러오기", Theme.PrimarySoft, Theme.Primary, () => Backup.ChooseFolder(true),
                        Theme.BigButtonHeight, Theme.LargeSize);
                return;
            }
            if (BackupWarning) BackupBanner(content);

            float cellW = (Theme.ReferenceResolution.x - Theme.Pad * 2 - 32) / 2f;
            float picH = cellW * 0.8f;
            var grid = UIKit.Node("Grid", content).gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(cellW, picH + 140);
            grid.spacing = new Vector2(32, 36);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            foreach (var photo in photos) PhotoCell(grid.transform, photo, cellW, picH);
        }

        void BackupBanner(Transform parent)
        {
            var card = UIKit.Card(parent, Theme.PrimarySoft, 1.6f, "BackupBanner");
            card.raycastTarget = true;
            card.gameObject.AddComponent<Button>().onClick.AddListener(() => App.Push(new BackupScreen()));
            UIKit.VStack(card, 8, 36, 36, 32, 32);
            bool off = Backup.State == BackupState.Off;
            UIKit.Label(card.transform, off ? "백업이 꺼져 있어요" : "백업이 안 되고 있어요", Theme.BodySize, Theme.Danger, true);
            UIKit.Label(card.transform, off ? "앱을 지우면 사진과 이름이 사라져요.\n여기를 눌러 백업을 켜 주세요." : "여기를 눌러 확인해 주세요.",
                Theme.SmallSize, Theme.Text);
        }

        void PhotoCell(Transform parent, PhotoEntry photo, float cellW, float picH)
        {
            var cell = UIKit.Card(parent, Color.white, 1.6f, "PhotoCell");
            cell.raycastTarget = true;
            var btn = cell.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.ColorTint;
            btn.onClick.AddListener(() => App.Push(new PhotoScreen(photo)));

            var picBox = UIKit.Node("Pic", cell.transform);
            picBox.anchorMin = new Vector2(0, 1);
            picBox.anchorMax = new Vector2(1, 1);
            picBox.pivot = new Vector2(0.5f, 1);
            picBox.offsetMin = new Vector2(14, -14 - picH + 14);
            picBox.offsetMax = new Vector2(-14, -14);
            picBox.gameObject.AddComponent<RectMask2D>();
            var pic = UIKit.Picture(picBox, TextureCache.Get(photo.thumbFile));
            UIKit.Stretch(pic.rectTransform);
            UIKit.Cover(pic, (cellW - 28) / (picH - 14));

            var names = photo.faces.Where(f => f.HasPerson).Select(f => DataStore.GetPerson(f.personId))
                .Where(p => p != null).Select(p => p.name).Distinct().ToList();
            int unknown = photo.faces.Count(f => !f.HasPerson || DataStore.GetPerson(f.personId) == null);
            string line1 = names.Count == 0
                ? (photo.faces.Count == 0 ? "얼굴 없음" : "이름을 넣어 주세요")
                : (names.Count <= 2 ? string.Join(", ", names) : $"{names[0]}, {names[1]} 외 {names.Count - 2}명");
            string line2 = unknown > 0 && names.Count > 0 ? $"모르는 얼굴 {unknown}명" : UIKit.FormatDate(photo.addedAt);

            var info = UIKit.Node("Info", cell.transform);
            info.anchorMin = new Vector2(0, 0);
            info.anchorMax = new Vector2(1, 0);
            info.pivot = new Vector2(0.5f, 0);
            info.offsetMin = new Vector2(24, 14);
            info.offsetMax = new Vector2(-24, 140);
            UIKit.VStack(info, 2, 0, 0, 0, 0, TextAnchor.MiddleLeft);
            var t1 = UIKit.Label(info, line1, 44, names.Count == 0 && photo.faces.Count > 0 ? Theme.Primary : Theme.Text, true);
            t1.textWrappingMode = TextWrappingModes.NoWrap;
            t1.overflowMode = TextOverflowModes.Ellipsis;
            var t2 = UIKit.Label(info, line2, Theme.SmallSize - 4, Theme.SubText);
            t2.textWrappingMode = TextWrappingModes.NoWrap;
            t2.overflowMode = TextOverflowModes.Ellipsis;
        }

        // ---------------- 사람 탭 ----------------

        void BuildPeople()
        {
            if (DataStore.Db.people.Count == 0)
            {
                var empty = UIKit.Label(m_Body,
                    "아직 등록된 사람이 없어요.\n\n'사진' 탭에서 사진을 열고\n얼굴을 누르면 이름과\n전화번호를 넣을 수 있어요.",
                    Theme.BodySize, Theme.SubText, false, TextAlignmentOptions.Center);
                UIKit.Stretch(empty.rectTransform, Theme.Pad, 120, Theme.Pad, 0);
                empty.alignment = TextAlignmentOptions.Top;
                return;
            }

            var searchBar = UIKit.DockTop(UIKit.Node("SearchBar", m_Body), SearchHeight);
            var search = UIKit.Input(searchBar, "이름으로 찾기");
            UIKit.Stretch((RectTransform)search.transform, Theme.Pad, 20, Theme.Pad, 20);
            search.text = m_Search;
            search.onValueChanged.AddListener(s => { m_Search = s; FillPeople(); });

            var scroll = UIKit.Scroll(m_Body, out m_PeopleList, 20, (int)Theme.Pad);
            UIKit.Stretch((RectTransform)scroll.transform, 0, SearchHeight, 0, 0);
            m_PeopleList.GetComponent<VerticalLayoutGroup>().padding.top = 8;
            FillPeople();
        }

        void FillPeople()
        {
            if (!m_PeopleList) return;
            UIKit.DestroyChildren(m_PeopleList);
            var q = (m_Search ?? "").Trim();
            var people = DataStore.PeopleSorted().Where(p => Matches(p, q)).ToList();
            if (people.Count == 0)
            {
                UIKit.Label(m_PeopleList, $"'{q}'(으)로 찾은 사람이 없어요.", Theme.BodySize, Theme.SubText, false, TextAlignmentOptions.Center);
                return;
            }
            foreach (var p in people) PersonRow(m_PeopleList, p);
        }

        static bool Matches(Person p, string q)
        {
            if (string.IsNullOrEmpty(q)) return true;
            return (p.name ?? "").Contains(q) || (p.relation ?? "").Contains(q) ||
                   (!string.IsNullOrEmpty(p.phone) && p.phone.Replace("-", "").Contains(q.Replace("-", "")));
        }

        void PersonRow(Transform parent, Person p)
        {
            var row = UIKit.Card(parent, Color.white, 1.6f, "PersonRow");
            row.raycastTarget = true;
            UIKit.Size(row, 210);
            UIKit.HStack(row, 32, 28, 36, 20, 20);
            var btn = row.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => App.Push(new PersonDetailScreen(p)));

            UIKit.Avatar(row.transform, TextureCache.Get(p.thumbFile), p.name, 166);
            var col = UIKit.Column(row.transform, 4);
            UIKit.Size(col, flexW: 1);
            var name = UIKit.Label(col, p.name, Theme.LargeSize, Theme.Text, true);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            int count = DataStore.PhotosOf(p.id).Count;
            var sub = string.IsNullOrEmpty(p.relation) ? $"사진 {count}장" : $"{p.relation} · 사진 {count}장";
            var subLabel = UIKit.Label(col, sub, Theme.SmallSize, Theme.SubText);
            subLabel.textWrappingMode = TextWrappingModes.NoWrap;
            subLabel.overflowMode = TextOverflowModes.Ellipsis;
            UIKit.Label(row.transform, ">", Theme.LargeSize, Theme.Line, true);
        }
    }
}
