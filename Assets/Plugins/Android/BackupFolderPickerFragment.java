package com.pictureinfo.backup;

import android.app.Activity;
import android.app.Fragment;
import android.app.FragmentManager;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.DocumentsContract;
import android.util.Log;

import com.unity3d.player.UnityPlayer;

/**
 * 시스템 폴더 고르기 화면을 띄우고, 고른 폴더의 읽기·쓰기 권한을 계속 갖도록 저장한다.
 * 결과는 "ok|<폴더 uri>", "cancel", "error" 로 Unity에 보낸다. 저장소 권한은 필요 없다.
 */
@SuppressWarnings("deprecation")
public class BackupFolderPickerFragment extends Fragment {
    private static final String TAG = "PictureInfoBackupPicker";
    private static final int REQUEST = 7302;
    private static final int ACCESS = Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_WRITE_URI_PERMISSION;

    public static void pick(final Activity activity, final String objectName, final String methodName) {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                FragmentManager fm = activity.getFragmentManager();
                if (fm.findFragmentByTag(TAG) != null) return;
                Bundle args = new Bundle();
                args.putString("object", objectName);
                args.putString("method", methodName);
                BackupFolderPickerFragment f = new BackupFolderPickerFragment();
                f.setArguments(args);
                fm.beginTransaction().add(f, TAG).commitAllowingStateLoss();
                fm.executePendingTransactions();
            }
        });
    }

    @Override
    public void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        if (savedInstanceState != null) return;
        try {
            Intent intent = new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE);
            intent.addFlags(ACCESS | Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION);
            if (Build.VERSION.SDK_INT >= 26) // '문서' 폴더에서 시작
                intent.putExtra(DocumentsContract.EXTRA_INITIAL_URI, DocumentsContract.buildDocumentUri(
                        "com.android.externalstorage.documents", "primary:Documents"));
            startActivityForResult(intent, REQUEST);
        } catch (ActivityNotFoundException | SecurityException e) {
            Log.w(TAG, "폴더 고르기 화면을 열 수 없음", e);
            finish("error");
        }
    }

    @Override
    public void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != REQUEST) return;
        Uri uri = data != null ? data.getData() : null;
        if (resultCode != Activity.RESULT_OK || uri == null) {
            finish("cancel");
            return;
        }
        try {
            getActivity().getContentResolver().takePersistableUriPermission(uri, ACCESS);
            finish("ok|" + uri);
        } catch (SecurityException e) {
            Log.w(TAG, "폴더 권한을 저장할 수 없음", e);
            finish("error");
        }
    }

    private void finish(String result) {
        UnityPlayer.UnitySendMessage(getArguments().getString("object"), getArguments().getString("method"), result);
        getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
    }
}
