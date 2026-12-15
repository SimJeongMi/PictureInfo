using System;
using System.Collections.Generic;

namespace PictureInfo
{
    /// <summary>사진 속 얼굴에 연결되는 사람 정보.</summary>
    [Serializable]
    public class Person
    {
        public string id;
        public string name;
        public string relation;
        public string phone;
        public string memo;
        /// <summary>데이터 폴더 기준 상대 경로 (예: faces/abc.jpg). 비어 있으면 대표 얼굴 없음.</summary>
        public string thumbFile;
        public long createdAt;
        public long updatedAt;
    }

    /// <summary>사진 한 장 안의 얼굴 하나. 좌표는 사진 크기 기준 0~1, 원점은 왼쪽 위.</summary>
    [Serializable]
    public class FaceTag
    {
        public string id;
        public float x, y, w, h;
        public float score;
        /// <summary>사용자가 직접 추가한 얼굴이면 true.</summary>
        public bool manual;
        /// <summary>연결된 사람 id. 비어 있으면 아직 누구인지 모름.</summary>
        public string personId;

        public bool HasPerson => !string.IsNullOrEmpty(personId);
    }

    [Serializable]
    public class PhotoEntry
    {
        public string id;
        public string file;       // photos/<id>.jpg
        public string thumbFile;  // thumbs/<id>.jpg
        public int width, height;
        public long addedAt;
        public string memo;
        public List<FaceTag> faces = new List<FaceTag>();
    }

    [Serializable]
    public class AppDatabase
    {
        public int version = 1;
        public List<Person> people = new List<Person>();
        public List<PhotoEntry> photos = new List<PhotoEntry>();
    }
}
