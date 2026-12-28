using System;
using UnityEngine;

namespace PictureInfo
{
    /// <summary>
    /// 휴대폰 주소록에서 한 사람을 골라 이름과 전화번호를 받아 온다.
    /// 시스템 주소록 화면을 쓰므로 연락처 권한이 필요 없고, 앱은 고른 한 사람만 볼 수 있다.
    /// </summary>
    public class ContactPicker : MonoBehaviour
    {
        [Serializable]
        class Result
        {
            public string status; // ok / cancel / error
            public string name;
            public string phone;
        }

        static ContactPicker s_Instance;
        Action<string, string> m_OnPicked;
        Action m_OnError;

        /// <summary>지금은 안드로이드만 지원 (에디터에서는 가짜 연락처로 화면을 확인).</summary>
        public static bool IsSupported => Application.isEditor || Application.platform == RuntimePlatform.Android;

        /// <summary>onPicked(이름, 전화번호). 사용자가 고르지 않고 돌아오면 아무것도 부르지 않는다.</summary>
        public static void Pick(Action<string, string> onPicked, Action onError)
        {
            if (!s_Instance)
            {
                var go = new GameObject("ContactPicker");
                DontDestroyOnLoad(go);
                s_Instance = go.AddComponent<ContactPicker>();
            }
            s_Instance.m_OnPicked = onPicked;
            s_Instance.m_OnError = onError;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var picker = new AndroidJavaClass("com.pictureinfo.contacts.ContactPickerFragment"))
                    picker.CallStatic("pick", activity, s_Instance.name, nameof(OnContactResult));
            }
            catch (AndroidJavaException e)
            {
                Debug.LogException(e);
                onError?.Invoke();
            }
#elif UNITY_EDITOR
            s_Instance.OnContactResult("{\"status\":\"ok\",\"name\":\"김영희\",\"phone\":\"010-1234-5678\"}");
#endif
        }

        // 자바 쪽에서 UnitySendMessage로 부른다.
        void OnContactResult(string json)
        {
            var r = JsonUtility.FromJson<Result>(json);
            var onPicked = m_OnPicked;
            var onError = m_OnError;
            m_OnPicked = null;
            m_OnError = null;
            if (r.status == "ok") onPicked?.Invoke(r.name, r.phone);
            else if (r.status == "error") onError?.Invoke();
        }
    }
}
