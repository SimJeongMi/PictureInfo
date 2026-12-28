package com.pictureinfo.contacts;

import android.app.Activity;
import android.app.Fragment;
import android.app.FragmentManager;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.ContactsContract.CommonDataKinds.Phone;
import android.telephony.PhoneNumberUtils;
import android.util.Log;

import com.unity3d.player.UnityPlayer;

import org.json.JSONException;
import org.json.JSONObject;

import java.util.Locale;

/**
 * 휴대폰의 주소록 화면을 띄워 전화번호 하나를 고르게 하고, 이름과 번호를 Unity로 돌려준다.
 * 고른 항목만 읽을 수 있는 임시 권한을 시스템이 주므로 READ_CONTACTS 권한이 필요 없다.
 * 화면 없는 Fragment가 결과를 받기 때문에 Activity나 매니페스트를 바꾸지 않아도 된다.
 */
@SuppressWarnings("deprecation")
public class ContactPickerFragment extends Fragment {
    private static final String TAG = "PictureInfoContactPicker";
    private static final int REQUEST = 7301;

    private static final String KEY_OBJECT = "object";
    private static final String KEY_METHOD = "method";

    /** Unity에서 호출. 결과는 UnitySendMessage(objectName, methodName, json)로 간다. */
    public static void pick(final Activity activity, final String objectName, final String methodName) {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                FragmentManager fm = activity.getFragmentManager();
                if (fm.findFragmentByTag(TAG) != null) return; // 이미 고르는 중 (두 번 누름)
                Bundle args = new Bundle();
                args.putString(KEY_OBJECT, objectName);
                args.putString(KEY_METHOD, methodName);
                ContactPickerFragment f = new ContactPickerFragment();
                f.setArguments(args);
                fm.beginTransaction().add(f, TAG).commitAllowingStateLoss();
                fm.executePendingTransactions();
            }
        });
    }

    @Override
    public void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        if (savedInstanceState != null) return; // 고르는 동안 화면이 다시 만들어진 경우: 또 띄우지 않고 결과만 기다린다
        try {
            Intent intent = new Intent(Intent.ACTION_PICK);
            intent.setType(Phone.CONTENT_TYPE); // 번호가 여러 개인 사람은 어느 번호인지까지 고르게 된다
            startActivityForResult(intent, REQUEST);
        } catch (ActivityNotFoundException | SecurityException e) {
            Log.w(TAG, "주소록을 열 수 없음", e);
            finish("error", null, null);
        }
    }

    @Override
    public void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != REQUEST) return;
        Uri uri = data != null ? data.getData() : null;
        if (resultCode != Activity.RESULT_OK || uri == null) {
            finish("cancel", null, null);
            return;
        }

        String[] columns = { Phone.DISPLAY_NAME, Phone.NUMBER };
        try (Cursor c = getActivity().getContentResolver().query(uri, columns, null, null, null)) {
            if (c != null && c.moveToFirst()) finish("ok", c.getString(0), format(c.getString(1)));
            else finish("error", null, null);
        } catch (RuntimeException e) {
            Log.w(TAG, "연락처를 읽을 수 없음", e);
            finish("error", null, null);
        }
    }

    /** 01012345678 처럼 붙어 있는 번호도 010-1234-5678 로 읽기 쉽게. */
    private static String format(String number) {
        if (number == null) return "";
        String formatted = PhoneNumberUtils.formatNumber(number, Locale.getDefault().getCountry());
        return formatted != null ? formatted : number;
    }

    private void finish(String status, String name, String phone) {
        JSONObject json = new JSONObject();
        try {
            json.put("status", status);
            json.put("name", name != null ? name : "");
            json.put("phone", phone != null ? phone : "");
        } catch (JSONException e) {
            Log.w(TAG, e);
        }
        UnityPlayer.UnitySendMessage(getArguments().getString(KEY_OBJECT), getArguments().getString(KEY_METHOD), json.toString());
        getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
    }
}
