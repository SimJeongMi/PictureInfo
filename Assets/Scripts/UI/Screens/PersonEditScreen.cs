using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>사람 정보 입력/수정. person이 null이면 새로 등록.</summary>
    public class PersonEditScreen : UIScreen
    {
        static readonly string[] Relations = { "가족", "친척", "친구", "동창", "이웃", "직장", "모임", "종교" };

        readonly Person m_Person;
        readonly Action<Person> m_OnSaved;
        Texture2D m_FaceTex; // 이 화면이 소유 (닫을 때 지움)

        TMP_InputField m_Name, m_Relation, m_Phone, m_Memo;
        string m_Initial;

        public PersonEditScreen(Person person, Texture2D ownedFaceTexture = null, Action<Person> onSaved = null)
        {
            m_Person = person;
            m_FaceTex = ownedFaceTexture;
            m_OnSaved = onSaved;
        }

        bool IsNew => m_Person == null;

        protected override void Build()
        {
            // 위: 취소 / 제목 / 저장
            var top = UIKit.Box(Root, Color.white, null, "TopBar");
            top.raycastTarget = true;
            UIKit.DockTop(top.rectTransform, Theme.TopBarHeight);
            UIKit.HStack(top, 12, 8, 28, 22, 22);
            UIKit.TextButton(top.transform, "← 취소", Theme.Text, () => App.Back(), 250, Theme.LargeSize);
            var title = UIKit.Label(top.transform, IsNew ? "새로운 사람" : "정보 편집", Theme.LargeSize, Theme.Text, true, TextAlignmentOptions.Center);
            UIKit.Size(title, flexW: 1);
            var save = UIKit.Button(top.transform, "저장", Theme.Primary, Color.white, Save, -1, Theme.LargeSize);
            UIKit.Size(save, width: 220, flexH: 1);
            var line = UIKit.Box(top.transform, Theme.Line, null, "Line");
            line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UIKit.DockBottom(line.rectTransform, 3);

            var scroll = UIKit.Scroll(Root, out var c, 18, (int)Theme.Pad);
            UIKit.Stretch((RectTransform)scroll.transform, 0, Theme.TopBarHeight, 0, 0);

            // 얼굴
            var faceRow = UIKit.Row(c, 0, "FaceRow");
            faceRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var tex = m_FaceTex != null ? (Texture)m_FaceTex : TextureCache.Get(m_Person?.thumbFile);
            UIKit.Avatar(faceRow, tex, m_Person?.name, 260);

            FieldLabel(c, "이름", "꼭 넣어 주세요");
            if (ContactPicker.IsSupported)
                UIKit.Button(c, "내 주소록에서 고르기", Theme.PrimarySoft, Theme.Primary, PickFromContacts, name: "ContactsButton");
            m_Name = UIKit.Input(c, "예) 김영희");

            FieldLabel(c, "관계", null);
            var chips = UIKit.Node("Relations", c).gameObject.AddComponent<GridLayoutGroup>();
            float chipW = (Theme.ReferenceResolution.x - Theme.Pad * 2 - 20 * 3) / 4f;
            chips.cellSize = new Vector2(chipW, 110);
            chips.spacing = new Vector2(20, 20);
            chips.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            chips.constraintCount = 4;
            foreach (var r in Relations)
            {
                var rel = r;
                UIKit.Button(chips.transform, r, Theme.PrimarySoft, Theme.Primary, () => m_Relation.text = rel, -1, Theme.BodySize - 2);
            }
            m_Relation = UIKit.Input(c, "예) 초등학교 친구, 막내 사위");

            FieldLabel(c, "전화번호", null);
            m_Phone = UIKit.Input(c, "예) 010-1234-5678");
            m_Phone.keyboardType = TouchScreenKeyboardType.PhonePad;

            FieldLabel(c, "메모", "어디서 만났는지, 기억할 점");
            m_Memo = UIKit.Input(c, "예) 2019년 동창회에서 다시 만남.\n손주 이름은 민준.", true, 340);

            UIKit.Size(UIKit.Node("Gap", c), 20);
            UIKit.Button(c, "저장하기", Theme.Primary, Color.white, Save, Theme.BigButtonHeight, Theme.LargeSize);
            if (!IsNew)
                UIKit.Button(c, "이 사람 지우기", Theme.Neutral, Theme.Danger, ConfirmDelete);

            if (!IsNew)
            {
                m_Name.text = m_Person.name;
                m_Relation.text = m_Person.relation;
                m_Phone.text = m_Person.phone;
                m_Memo.text = m_Person.memo;
            }
            m_Initial = Snapshot();
        }

        static void FieldLabel(Transform parent, string text, string hint)
        {
            var row = UIKit.Row(parent, 16, "FieldLabel");
            UIKit.Size(row, 90);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.LowerLeft;
            UIKit.Label(row, text, Theme.BodySize, Theme.Text, true);
            if (!string.IsNullOrEmpty(hint)) UIKit.Label(row, hint, Theme.SmallSize - 4, Theme.SubText);
        }

        public override void OnShow() => App.SetBackground(Theme.Bg, Color.white, Theme.Bg); // 위 막대가 흰색

        string Snapshot() => $"{m_Name.text}\n{m_Relation.text}\n{m_Phone.text}\n{m_Memo.text}";

        public override bool OnBack()
        {
            if (Snapshot() == m_Initial) return false;
            App.Confirm("저장하지 않고 나갈까요?", "입력한 내용이 사라져요.", "나가기", Theme.Danger, () => App.Pop(), "계속 쓰기");
            return true;
        }

        /// <summary>주소록에서 고른 사람의 이름과 전화번호를 채운다. 관계와 메모는 그대로 둔다.</summary>
        void PickFromContacts()
        {
            ContactPicker.Pick((name, phone) =>
            {
                if (!Root) return; // 그사이 화면이 닫힘
                if (!string.IsNullOrWhiteSpace(name)) m_Name.text = name.Trim();
                if (!string.IsNullOrWhiteSpace(phone)) m_Phone.text = phone.Trim();
                App.Toast("이름과 전화번호를 넣었어요.");
            }, () => App.Toast("주소록에서 가져오지 못했어요.\n직접 넣어 주세요."));
        }

        void Save()
        {
            var name = (m_Name.text ?? "").Trim();
            if (name.Length == 0)
            {
                App.Toast("이름을 넣어 주세요.");
                m_Name.ActivateInputField();
                return;
            }

            Person result;
            if (IsNew) result = DataStore.CreatePerson(name, m_Relation.text, m_Phone.text, m_Memo.text);
            else
            {
                DataStore.UpdatePerson(m_Person, name, m_Relation.text, m_Phone.text, m_Memo.text);
                result = m_Person;
            }
            // 콜백(얼굴 연결 등)을 먼저 처리해야 이전 화면이 바뀐 내용으로 다시 그려진다.
            m_OnSaved?.Invoke(result);
            m_Initial = Snapshot();
            App.Pop();
            if (!IsNew) App.Toast("저장했어요.");
        }

        void ConfirmDelete()
        {
            App.Confirm($"{m_Person.name}님을 지울까요?",
                "사진은 그대로 남고,\n얼굴에 붙은 이름표만 떨어져요.",
                "지우기", Theme.Danger, () =>
                {
                    DataStore.DeletePerson(m_Person);
                    m_Initial = Snapshot();
                    App.Pop();
                    App.Toast("지웠어요.");
                });
        }

        public override void Dispose()
        {
            base.Dispose();
            if (m_FaceTex) UnityEngine.Object.Destroy(m_FaceTex);
            m_FaceTex = null;
        }
    }
}
