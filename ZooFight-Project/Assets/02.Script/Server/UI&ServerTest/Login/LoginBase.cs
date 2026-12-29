using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LoginBase : MonoBehaviour
{
    [SerializeField]
    private TextMeshProUGUI textMessage;

    // 잘못 입력한 칸의 색. 칸 안의 어두운 글자가 읽히도록 밝은 빨강을 쓴다
    private static readonly Color ErrorColor = new Color(1.0f, 0.55f, 0.52f);

    protected void ResetUI(params Image[] images)
    {
        textMessage.text = string.Empty;
        for(int i=0; i < images.Length; i++)
        {
            images[i].color=Color.white;
        }
    }

    protected void SetMessage(string msg)
    {
        textMessage.text = msg;
    }

    protected void GuideForIncorrectlyEnteredData(Image image, string msg)
    {
        textMessage.text = msg;
        image.color = ErrorColor;
    }

    protected bool isFieldDataEmpty(Image image, string field, string result)
    {
        if (field.Trim().Equals(""))
        {
            GuideForIncorrectlyEnteredData(image, $"\"{result}\" 필드를 채워주세요.");
            return true;
        }
        return false;
    }
}
