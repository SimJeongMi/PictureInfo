using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>백업 상태를 보고 켜기, 불러오기, 폴더 바꾸기, 끄기를 하는 화면.</summary>
    public class BackupScreen : UIScreen
    {
        RectTransform m_Content;
        static BackupManager Backup => BackupManager.Instance;

        protected override void Build()
        {
            var top = UIKit.Box(Root, Color.white, null, "TopBar");
            top.raycastTarget = true;
            UIKit.DockTop(top.rectTransform, Theme.TopBarHeight);
            UIKit.HStack(top, 12, 8, 28, 22, 22);
            UIKit.TextButton(top.transform, "← 뒤로", Theme.Text, () => App.Back(), 250, Theme.LargeSize);
            var line = UIKit.Box(top.transform, Theme.Line, null, "Line");
            line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UIKit.DockBottom(line.rectTransform, 3);

            var scroll = UIKit.Scroll(Root, out m_Content, 28, (int)Theme.Pad);
            UIKit.Stretch((RectTransform)scroll.transform, 0, Theme.TopBarHeight, 0, 0);
            Backup.Changed += Rebuild;
        }

        public override void Dispose()
        {
            if (Backup) Backup.Changed -= Rebuild;
            base.Dispose();
        }

        public override void OnShow()
        {
            App.SetBackground(Theme.Bg, Color.white, Theme.Bg);
            Rebuild();
        }

        void Rebuild()
        {
            UIKit.DestroyChildren(m_Content);
            var state = Backup.State;

            var card = UIKit.Card(m_Content, Color.white, 1.6f, "StatusCard");
            UIKit.VStack(card, 20, 44, 44, 48, 48);
            var (title, message) = Describe(state);
            UIKit.Label(card.transform, title, Theme.TitleSize, state == BackupState.On ? Theme.Call : Theme.Danger, true, TextAlignmentOptions.Center);
            UIKit.Label(card.transform, message, Theme.BodySize, Theme.Text, false, TextAlignmentOptions.Center);

            if (state == BackupState.Off || state == BackupState.NeedsFolder)
            {
                Big(state == BackupState.Off ? "백업 켜기" : "폴더 다시 고르기", Theme.Primary, Color.white, () => Backup.ChooseFolder(false));
                if (state == BackupState.Off)
                    Big("백업한 앨범 불러오기", Theme.PrimarySoft, Theme.Primary, () => Backup.ChooseFolder(true));
            }
            else
            {
                Big("지금 백업하기", Theme.Primary, Color.white, Backup.BackupNow);
                Big("백업 폴더 바꾸기", Theme.PrimarySoft, Theme.Primary, () => Backup.ChooseFolder(false));
                Big("백업 끄기", Theme.Neutral, Theme.Text, () => App.Confirm("백업을 끌까요?",
                    "이제부터 바뀐 내용은\n백업되지 않아요.\n이미 저장된 백업은 남아 있어요.", "끄기", Theme.Danger, Backup.TurnOff));
            }

            UIKit.Label(m_Content,
                "사진과 이름, 전화번호를 휴대폰의 폴더에 따로 저장해요. 앱을 지웠다가 다시 깔아도 불러올 수 있어요.\n\n" +
                $"그 폴더에 생기는 '{BackupSync.FolderName}' 폴더는 지우지 마세요. 휴대폰을 초기화하거나 바꾸면 백업도 사라져요.",
                Theme.SmallSize, Theme.SubText, false, TextAlignmentOptions.TopLeft);
        }

        static (string, string) Describe(BackupState state)
        {
            if (state == BackupState.Off) return ("백업이 꺼져 있어요", "앱을 지우면 사진과 이름이\n모두 사라져요.");
            if (state == BackupState.NeedsFolder) return ("백업이 멈췄어요", "백업 폴더를 열 수 없어요.\n폴더를 다시 골라 주세요.");
            if (Backup.Working) return ("백업이 켜져 있어요", "지금 저장하고 있어요…");
            var last = Backup.LastBackup;
            var when = last.HasValue ? $"마지막 백업\n{last.Value.Month}월 {last.Value.Day}일 {last.Value:HH:mm}" : "곧 첫 백업을 시작해요.";
            return state == BackupState.Failed
                ? ("백업하지 못했어요", "저장 공간이 넉넉한지 확인하고\n'지금 백업하기'를 눌러 주세요.")
                : ("백업이 켜져 있어요", when);
        }

        void Big(string text, Color bg, Color fg, System.Action onClick) =>
            UIKit.Button(m_Content, text, bg, fg, onClick, Theme.BigButtonHeight, Theme.LargeSize);
    }
}
