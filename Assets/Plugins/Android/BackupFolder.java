package com.pictureinfo.backup;

import android.content.ContentResolver;
import android.content.Context;
import android.content.UriPermission;
import android.database.Cursor;
import android.net.Uri;
import android.provider.DocumentsContract;
import android.provider.DocumentsContract.Document;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.util.HashMap;
import java.util.Map;

/**
 * 사용자가 고른 폴더(예: 문서) 안의 백업 폴더를 읽고 쓴다. 앱 전용 폴더가 아니라서 앱을 지워도 남는다.
 * 한 번에 한 작업 스레드에서만 쓴다. 실패는 모두 예외로 알린다.
 */
public class BackupFolder {
    private static final String[] COLUMNS = { Document.COLUMN_DOCUMENT_ID, Document.COLUMN_DISPLAY_NAME, Document.COLUMN_SIZE };

    private final ContentResolver resolver;
    private final Uri tree;
    private final String baseId; // null = 백업 폴더가 아직 없음
    private final Map<String, String> dirIds = new HashMap<>();
    private final Map<String, Map<String, String>> fileIds = new HashMap<>();

    /** create가 false면 없을 때 만들지 않는다 (exists()로 확인). */
    public BackupFolder(Context context, String treeUri, String folderName, boolean create) throws IOException {
        resolver = context.getContentResolver();
        tree = Uri.parse(treeUri);
        String rootId = DocumentsContract.getTreeDocumentId(tree);
        if (folderName.equals(displayName(rootId))) {
            baseId = rootId; // 다시 설치한 뒤 백업 폴더 자체를 고른 경우
        } else {
            String id = children(rootId, null).get(folderName);
            baseId = id == null && create ? create(rootId, Document.MIME_TYPE_DIR, folderName) : id;
        }
    }

    /** 고를 때 받은 읽기·쓰기 권한이 아직 있는지. 앱을 지우면 사라진다. */
    public static boolean hasAccess(Context context, String treeUri) {
        Uri uri = Uri.parse(treeUri);
        for (UriPermission p : context.getContentResolver().getPersistedUriPermissions())
            if (p.getUri().equals(uri) && p.isReadPermission() && p.isWritePermission()) return true;
        return false;
    }

    public boolean exists() { return baseId != null; }

    /** 한 줄에 "크기\t이름". dir이 ""이면 백업 폴더 바로 아래. */
    public String list(String dir) throws IOException {
        StringBuilder sb = new StringBuilder();
        String id = dirId(dir, false);
        fileIds.put(dir, id == null ? new HashMap<String, String>() : children(id, sb));
        return sb.toString();
    }

    public void write(String dir, String name, String sourcePath) throws IOException {
        Map<String, String> files = files(dir);
        String id = files.get(name);
        if (id == null) {
            String mime = name.endsWith(".jpg") ? "image/jpeg" : "application/octet-stream";
            id = create(dirId(dir, true), mime, name);
            files.put(name, id);
        }
        try (InputStream in = new FileInputStream(sourcePath);
             OutputStream out = resolver.openOutputStream(uri(id), "wt")) {
            copy(in, out);
        }
    }

    public void read(String dir, String name, String targetPath) throws IOException {
        String id = files(dir).get(name);
        if (id == null) throw new IOException("백업에 없음: " + dir + "/" + name);
        try (InputStream in = resolver.openInputStream(uri(id));
             OutputStream out = new FileOutputStream(new File(targetPath))) {
            copy(in, out);
        }
    }

    public void delete(String dir, String name) throws IOException {
        String id = files(dir).remove(name);
        if (id != null) DocumentsContract.deleteDocument(resolver, uri(id));
    }

    private Uri uri(String id) { return DocumentsContract.buildDocumentUriUsingTree(tree, id); }

    private Map<String, String> files(String dir) throws IOException {
        if (!fileIds.containsKey(dir)) list(dir);
        return fileIds.get(dir);
    }

    private String dirId(String dir, boolean create) throws IOException {
        if (baseId == null) return null;
        if (dir.isEmpty()) return baseId;
        String id = dirIds.get(dir);
        if (id == null) {
            id = children(baseId, null).get(dir);
            if (id == null && create) id = create(baseId, Document.MIME_TYPE_DIR, dir);
            if (id != null) dirIds.put(dir, id);
        }
        return id;
    }

    private String create(String parentId, String mime, String name) throws IOException {
        Uri made = DocumentsContract.createDocument(resolver, uri(parentId), mime, name);
        if (made == null) throw new IOException("만들 수 없음: " + name);
        String id = DocumentsContract.getDocumentId(made);
        String actual = displayName(id);
        if (!name.equals(actual)) { // 같은 이름이 숨어 있으면 "이름 (1)"로 만들어진다
            DocumentsContract.deleteDocument(resolver, made);
            throw new IOException("이름이 바뀜: " + name + " -> " + actual);
        }
        return id;
    }

    private String displayName(String id) throws IOException {
        try (Cursor c = resolver.query(uri(id), COLUMNS, null, null, null)) {
            if (c == null || !c.moveToFirst()) throw new IOException("폴더를 찾을 수 없음: " + id);
            return c.getString(1);
        }
    }

    private Map<String, String> children(String parentId, StringBuilder lines) throws IOException {
        Map<String, String> map = new HashMap<>();
        Uri uri = DocumentsContract.buildChildDocumentsUriUsingTree(tree, parentId);
        try (Cursor c = resolver.query(uri, COLUMNS, null, null, null)) {
            if (c == null) throw new IOException("폴더를 읽을 수 없음");
            while (c.moveToNext()) {
                map.put(c.getString(1), c.getString(0));
                if (lines != null) lines.append(c.getLong(2)).append('\t').append(c.getString(1)).append('\n');
            }
        }
        return map;
    }

    private static void copy(InputStream in, OutputStream out) throws IOException {
        if (in == null || out == null) throw new IOException("파일을 열 수 없음");
        byte[] buffer = new byte[64 * 1024];
        int n;
        while ((n = in.read(buffer)) > 0) out.write(buffer, 0, n);
        out.flush();
    }
}
