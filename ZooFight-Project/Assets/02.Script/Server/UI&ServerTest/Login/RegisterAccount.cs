using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BackEnd;
using Unity.VisualScripting;
using static BackEnd.SendQueue;

public class RegisterAccount : LoginBase
{
    [SerializeField]
    private Image imageID;
    [SerializeField]
    private TMP_InputField inputFieldID;
    [SerializeField]
    private Image imagePW;
    [SerializeField]
    private TMP_InputField inputFieldPW;
    [SerializeField]
    private Image imageConfirmPW;
    [SerializeField]
    private TMP_InputField inputFieldConfirmPW;
    [SerializeField]
    private Image imageEmail;
    [SerializeField]
    private TMP_InputField inputFieldEmail;
    [SerializeField]
    private Image imageNickname;
    [SerializeField]
    private TMP_InputField inputFieldNickName;

    //[SerializeField]
    //private Button btnNicknameAccept;
    [SerializeField]
    private Button btnRegisterAccount;

    //private bool nickNameAccept=false;

    // 매칭 화면의 카드에 잘리지 않고 들어가는 길이다 (GameSceneManager.FitProfileName)
    private const int NicknameMinLength = 2;
    private const int NicknameMaxLength = 10;

    // 계정은 만들어졌지만 닉네임이 거절된 아이디. 이 아이디로 다시 누르면 닉네임만 다시 보낸다
    private string nicknamePendingID = null;

    private void Awake()
    {
        inputFieldNickName.characterLimit = NicknameMaxLength;
        if (inputFieldNickName.placeholder is TMP_Text placeholder)
        {
            placeholder.text = $"닉네임 ({NicknameMinLength}~{NicknameMaxLength}자)";
        }
    }

    private bool IsNicknameValid()
    {
        string nickname = inputFieldNickName.text;
        if (nickname != nickname.Trim())
        {
            GuideForIncorrectlyEnteredData(imageNickname, "닉네임 앞뒤에는 공백을 쓸 수 없습니다.");
            return false;
        }
        if (nickname.Length < NicknameMinLength || nickname.Length > NicknameMaxLength)
        {
            GuideForIncorrectlyEnteredData(imageNickname, $"닉네임은 {NicknameMinLength}~{NicknameMaxLength}자로 정해 주세요.");
            return false;
        }
        // 숫자나 기호만 있으면 점수나 번호로 보인다
        if (!nickname.Any(char.IsLetter))
        {
            GuideForIncorrectlyEnteredData(imageNickname, "닉네임에는 한글이나 영문이 들어가야 합니다.");
            return false;
        }
        return true;
    }

    public void OnClickNicknameAccept()
    {
        ResetUI(imageNickname);

        if (isFieldDataEmpty(imageNickname, inputFieldNickName.text, "닉네임")) return;
        //btnNicknameAccept.interactable = false;
        SetMessage("닉네임 확인 중 . . . ");

        NicknameAccept();
    }

    private void NicknameAccept()
    {
        Backend.BMember.UpdateNickname(inputFieldNickName.text, callback =>
        {
            //btnNicknameAccept.interactable = true;

            if (callback.IsSuccess())
            {
                //nickNameAccept = true;
                SetMessage("사용가능한 닉네임입니다.");
                return;
            }
            else
            {
                GuideForIncorrectlyEnteredData(imageNickname, GetNicknameErrorMessage(callback));
            }
        });
    }

    private string GetNicknameErrorMessage(BackendReturnObject callback)
    {
        switch (int.Parse(callback.GetStatusCode()))
        {
            case 400:
                return "닉네임이 비어있거나 20자 이상이거나 앞/뒤 공백이 있습니다.";
            case 409:
                return "이미 존재하는 닉네임입니다.";
            default:
                return callback.GetMessage();
        }
    }

    public void OnClickRegisterAccount()
    {
        ResetUI(imageID, imagePW, imageConfirmPW, imageEmail, imageNickname);

        if (isFieldDataEmpty(imageID, inputFieldID.text, "아이디")) return;
        if (isFieldDataEmpty(imagePW, inputFieldPW.text, "비밀번호")) return;
        if (isFieldDataEmpty(imageConfirmPW, inputFieldConfirmPW.text, "비밀번호 확인")) return;
        if (isFieldDataEmpty(imageEmail, inputFieldEmail.text, "이메일")) return;
        if (isFieldDataEmpty(imageNickname, inputFieldNickName.text, "닉네임")) return;
        if (!IsNicknameValid()) return;

        //if (!nickNameAccept)
        //{
        //    SetMessage("닉네임 확인 버튼을 눌러주세요.");
        //    return;
        //}

        if (!inputFieldPW.text.Equals(inputFieldConfirmPW.text))
        {
            GuideForIncorrectlyEnteredData(imageConfirmPW, "비밀번호가 일치하지 않습니다.");
            return;
        }

        if (!inputFieldEmail.text.Contains("@"))
        {
            GuideForIncorrectlyEnteredData(imageEmail, "메일 형식이 잘못되었습니다.(ex. adress@xx.xx");
            return;
        }

        btnRegisterAccount.interactable = false;

        // 계정은 이미 만들어졌으므로 거절된 닉네임만 다시 보낸다
        if (nicknamePendingID == inputFieldID.text)
        {
            SetMessage("닉네임 설정 중입니다. . .");
            SendNickname(false);
            return;
        }

        SetMessage("계정 생성중입니다. . .");

        CustomSignUp();
    }

    private void CustomSignUp()
    {
        Backend.BMember.CustomSignUp(inputFieldID.text, inputFieldPW.text, callback =>
        {
            if (callback.IsSuccess())
            {
                Backend.BMember.UpdateCustomEmail(inputFieldEmail.text, callback =>
                {
                    if (callback.IsSuccess())
                    {
                        SendNickname(true);
                    }
                    else
                    {
                        btnRegisterAccount.interactable = true;
                    }
                });
            }
            else
            {
                btnRegisterAccount.interactable = true;
                string message = string.Empty;

                 switch (int.Parse(callback.GetStatusCode()) )
                {
                    case 409:
                        message = "이미 존재하는 아이디입니다.";
                        break;
                    case 403:
                    case 401:
                    case 400:
                    default:
                        message = callback.GetMessage();
                        break;
                }

                if (message.Contains("아이디"))
                {
                    GuideForIncorrectlyEnteredData(imageID, message);
                }
                else
                {
                    SetMessage(message);
                }
            }
        });
    }

    // 만들어진 계정에 닉네임을 정한다. 거절되면 이유를 보여 주고, 같은 버튼으로 닉네임만 다시 보낼 수 있게 한다
    private void SendNickname(bool isNewAccount)
    {
        string id = inputFieldID.text;
        string nickname = inputFieldNickName.text;
        Backend.BMember.UpdateNickname(nickname, callback =>
        {
            btnRegisterAccount.interactable = true;

            if (callback.IsSuccess())
            {
                nicknamePendingID = null;
                SetMessage($"계정 생성 성공. {nickname}님 환영합니다.");
            }
            else
            {
                nicknamePendingID = id;
                GuideForIncorrectlyEnteredData(imageNickname, $"{GetNicknameErrorMessage(callback)}\n계정은 만들어졌으니 닉네임만 바꿔 주세요.");
            }

            // 새 계정의 게임 정보는 닉네임 결과와 관계없이 한 번만 만든다
            if (isNewAccount) BackendGameData.Inst.GameDataInsert();
        });
    }

    public void InputFieldClear()
    {
        ResetUI(imageID, imagePW, imageConfirmPW, imageEmail, imageNickname);
    }
}
