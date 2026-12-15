using UnityEngine;

namespace PictureInfo
{
    /// <summary>화면 하나. AppController가 스택으로 관리한다 (Push = 앞으로, Pop = 뒤로).</summary>
    public abstract class UIScreen
    {
        public RectTransform Root { get; private set; }
        protected static AppController App => AppController.Instance;

        public void Create(RectTransform parent)
        {
            Root = UIKit.Node(GetType().Name, parent);
            UIKit.Stretch(Root);
            Build();
        }

        /// <summary>처음 한 번 화면 뼈대를 만든다.</summary>
        protected abstract void Build();

        /// <summary>맨 앞에 올 때마다 호출 (처음 + 뒤 화면에서 돌아왔을 때). 데이터가 바뀌었을 수 있으니 여기서 내용을 다시 그린다.</summary>
        public virtual void OnShow() { }

        public virtual void OnHide() { }

        /// <summary>뒤로 가기를 화면이 직접 처리했으면 true.</summary>
        public virtual bool OnBack() => false;

        public virtual void Dispose()
        {
            if (Root) Object.Destroy(Root.gameObject);
        }
    }
}
