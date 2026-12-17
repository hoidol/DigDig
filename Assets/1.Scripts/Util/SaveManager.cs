using UnityEngine;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
public class SaveManager
{
    private static readonly string EncryptionKey = "4W8vrR4P2jwdEIoQlIuwcnzCLUk28Jvj"; // 16, 24, 32 문자 길이로 설정

    // (2026-11-30) 계정 삭제 후 true → 앱이 꺼질 때까지 아무것도 다시 저장하지 않음 (지운 파일이 되살아나지 않게)
    public static bool SaveLocked;

    // (2026-11-30) 계정 삭제: 기기의 저장 파일(*.json, persistentDataPath 바로 아래)을 전부 지움. 에디터는 Assets의 테스트 파일이라 지우지 않음
    public static void DeleteAllLocalData()
    {
        SaveLocked = true;
#if !UNITY_EDITOR
        foreach (string path in Directory.GetFiles(Application.persistentDataPath, "*.json", SearchOption.TopDirectoryOnly))
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveManager] 파일 삭제 실패 {path} : {e.Message}");
            }
        }
#endif
    }

    //SaveFile() fName로 저장하기 + T 타입의 데이터를 파일 이름
    public static void SaveData<T>(string fName, T data)
    {
        if (SaveLocked)
            return;
        fName = fName + ".json";
#if UNITY_EDITOR
        string path = Path.Combine(Application.dataPath, fName);
#else
        string path = Path.Combine(Application.persistentDataPath, fName);
#endif
        //Debug.Log($"데이터 로드 경로 : {path}");
        if (!File.Exists(path))
        {
            File.Create(path).Close();
        }

        string jsonData = JsonUtility.ToJson(data, true);
        string encryptedData = Encrypt(jsonData, EncryptionKey); // 데이터 암호화
        File.WriteAllText(path, encryptedData);

    }

    // LoadFile 데이터 로드하기
    public static T LoadData<T>(string fName)
    {
        T data = default;
        fName = fName + ".json";
#if UNITY_EDITOR //유니티 에디터에서만 동작되는 코드
        string path = Path.Combine(Application.dataPath, fName);
#else
				//에디터가 아닌 경우 
        string path = Path.Combine(Application.persistentDataPath, fName);
#endif
        //Debug.Log($"데이터 세이브 경로 : {path}");

        if (File.Exists(path))
        {

            string fileContent = File.ReadAllText(path);
            string decryptedData;

            try
            {
                // 데이터 복호화 시도
                decryptedData = Decrypt(fileContent, EncryptionKey);
            }
            catch
            {
                // 복호화 실패: 암호화되지 않은 데이터로 간주
                Debug.LogWarning("파일이 암호화되지 않았습니다. 암호화된 상태로 다시 저장합니다.");

                // JSON 데이터를 암호화하고 다시 저장
                decryptedData = fileContent; // 원본 데이터를 그대로 사용
                string encryptedData = Encrypt(decryptedData, EncryptionKey);
                File.WriteAllText(path, encryptedData);
            }

            // 복호화된 데이터를 JSON으로 변환
            data = JsonUtility.FromJson<T>(decryptedData);
        }

        return data;
    }
    // (2026-12-17) 암호화한 글씨 파일 (persistentDataPath, 에디터도 항상 암호화). 예: 서버 게임 수치 캐시(RemoteGameData)
    //   확장자는 호출하는 쪽에서 (.json이 아니면 계정 삭제 DeleteAllLocalData 대상 아님). 실패·복호화 실패 = null
    public static void SaveEncryptedText(string fileName, string text)
    {
        string path = Path.Combine(Application.persistentDataPath, fileName);
        try
        {
            File.WriteAllText(path, AesEncrypt(text ?? "", EncryptionKey));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveManager] {fileName} 저장 실패 : {e.Message}");
        }
    }

    public static string LoadEncryptedText(string fileName)
    {
        string path = Path.Combine(Application.persistentDataPath, fileName);
        if (!File.Exists(path))
            return null;
        try
        {
            return AesDecrypt(File.ReadAllText(path), EncryptionKey);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveManager] {fileName} 읽기 실패(손상·변조) : {e.Message}");
            return null;
        }
    }

    public static void DeleteFile(string fileName)
    {
        string path = Path.Combine(Application.persistentDataPath, fileName);
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveManager] {fileName} 삭제 실패 : {e.Message}");
        }
    }

    // (2026-12-17) 글씨 그대로 암호화/복호화 (Resources 기본 게임 수치 RemoteGameData/gameData 등). 복호화 실패 = null
    public static string EncryptText(string text) => AesEncrypt(text ?? "", EncryptionKey);
    public static string DecryptText(string encrypted)
    {
        if (string.IsNullOrWhiteSpace(encrypted))
            return null;
        try { return AesDecrypt(encrypted.Trim(), EncryptionKey); }
        catch { return null; }
    }

    static string AesEncrypt(string plainText, string key)
    {
        using (Aes aes = Aes.Create())
        {
            aes.Key = Encoding.UTF8.GetBytes(key);
            aes.IV = new byte[16];
            using (var encryptor = aes.CreateEncryptor(aes.Key, aes.IV))
            {
                byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
                return Convert.ToBase64String(encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length));
            }
        }
    }

    static string AesDecrypt(string encryptedText, string key)
    {
        using (Aes aes = Aes.Create())
        {
            aes.Key = Encoding.UTF8.GetBytes(key);
            aes.IV = new byte[16];
            using (var decryptor = aes.CreateDecryptor(aes.Key, aes.IV))
            {
                byte[] encryptedBytes = Convert.FromBase64String(encryptedText);
                return Encoding.UTF8.GetString(decryptor.TransformFinalBlock(encryptedBytes, 0, encryptedBytes.Length));
            }
        }
    }

    // 데이터 암호화
    private static string Encrypt(string plainText, string key)
    {
#if UNITY_EDITOR
        return plainText;
#else
        byte[] keyBytes = Encoding.UTF8.GetBytes(key);
        using (Aes aes = Aes.Create())
        {
            aes.Key = keyBytes;
            aes.IV = new byte[16]; // 초기화 벡터 (IV)는 기본적으로 0으로 설정
            using (var encryptor = aes.CreateEncryptor(aes.Key, aes.IV))
            {
                byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
                byte[] encryptedBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
                return Convert.ToBase64String(encryptedBytes);
            }
        }
#endif
    }

    // 데이터 복호화
    private static string Decrypt(string encryptedText, string key)
    {
#if UNITY_EDITOR
        return encryptedText;
#else

        byte[] keyBytes = Encoding.UTF8.GetBytes(key);
        using (Aes aes = Aes.Create())
        {
            aes.Key = keyBytes;
            aes.IV = new byte[16]; // 초기화 벡터 (IV)는 암호화 시와 동일하게 설정
            using (var decryptor = aes.CreateDecryptor(aes.Key, aes.IV))
            {
                byte[] encryptedBytes = Convert.FromBase64String(encryptedText);
                byte[] decryptedBytes = decryptor.TransformFinalBlock(encryptedBytes, 0, encryptedBytes.Length);
                return Encoding.UTF8.GetString(decryptedBytes);
            }
        }
#endif
    }
}
