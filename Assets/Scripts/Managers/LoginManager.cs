using System.Threading.Tasks;
using TMPro;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

public enum RequestStatus
{
    UserNotFound,

    WrongPassword,
    Success,
    NetworkError,
    UnknownError,
    UserAlreadyExists,

}
public class LoginManager : MonoBehaviour
{
    [SerializeField] private const string defaultPassword = "123abcX!";
    [SerializeField] private TMP_InputField loginUsernameInput;
    [SerializeField] private TMP_InputField registerUsernameInput;
    [SerializeField] private TextMeshProUGUI errorLabel;

    [SerializeField] private GameObject MainMenuManagerObject; // Reference to the MainMenuManager GameObject
    
    
    private async void Start()
    {
        errorLabel.gameObject.SetActive(false);
        
        await UnityServices.InitializeAsync();
        Debug.Log("Unity Services Ready");
    }

    public async void OnSignUpButtonClicked()
    {
        if (await SignUpAsync()==RequestStatus.Success)
        {
            
            MainMenuManager mainMenuManager = MainMenuManagerObject.GetComponent<MainMenuManager>();
            if (mainMenuManager != null)
            {
                mainMenuManager.ShowMainMenu();
            }
            else
            {
                Debug.LogError("MainMenuManager component not found on the referenced GameObject.");
            }
        }
    }

    
    public async Task<RequestStatus> SignUpAsync()
    {
        try
        {
            await AuthenticationService.Instance.SignUpWithUsernamePasswordAsync(registerUsernameInput.text, defaultPassword);
        }
        catch (AuthenticationException ex)
        {
            // למשל: שם משתמש תפוס או סיסמה חלשה מדי
            Debug.LogError($"username already exists: {ex.Message}");
            errorLabel.gameObject.SetActive(true);
            errorLabel.text = "username already exists";
            return RequestStatus.UserAlreadyExists;
        }
        catch (RequestFailedException ex)
        {
            Debug.LogError($"Sign-up failed: {ex.Message} (Code: {ex.ErrorCode})");

            // Username already taken (HTTP 409 Conflict / already exists)
            if (ex.Message.Contains("already exists", System.StringComparison.OrdinalIgnoreCase) ||
                ex.Message.Contains("already in use", System.StringComparison.OrdinalIgnoreCase) ||
                ex.Message.Contains("409"))
            {
                errorLabel.gameObject.SetActive(true);
                errorLabel.text = "username already exists";
                return RequestStatus.UserAlreadyExists;
            }

            // Invalid username format or weak password (HTTP 400 / InvalidParameters)
            if (ex.ErrorCode == AuthenticationErrorCodes.InvalidParameters ||
                ex.Message.Contains("password", System.StringComparison.OrdinalIgnoreCase) ||
                ex.Message.Contains("username", System.StringComparison.OrdinalIgnoreCase))
            {
                errorLabel.gameObject.SetActive(true);
                errorLabel.text = "invalid username";
                return RequestStatus.WrongPassword; // or add a dedicated enum value if you want
            }
            errorLabel.gameObject.SetActive(true);
            errorLabel.text = "network error";
            return RequestStatus.NetworkError;
        }
        Debug.Log($"signed up successfully! Player ID: {AuthenticationService.Instance.PlayerId}");
        errorLabel.text = "";
        errorLabel.gameObject.SetActive(false);
        ShiftSession.username = registerUsernameInput.text; // Store the username in ShiftSession
        return RequestStatus.Success;
    }

    public async void OnSignInButtonClicked()
    {
        if (await SignInAsync()==RequestStatus.Success)
        {
            
            MainMenuManager mainMenuManager = MainMenuManagerObject.GetComponent<MainMenuManager>();
            if (mainMenuManager != null)
            {
                mainMenuManager.ShowMainMenu();
            }
            else
            {
                Debug.LogError("MainMenuManager component not found on the referenced GameObject.");
            }
        }
    }

    
    public async Task<RequestStatus> SignInAsync()
    {
        try
        {
            await AuthenticationService.Instance.SignInWithUsernamePasswordAsync(loginUsernameInput.text, defaultPassword);
        }
        catch (AuthenticationException ex)
        {
            
            Debug.LogError($"wrong username or password: {ex.Message}");
            errorLabel.gameObject.SetActive(true);
            errorLabel.text = "wrong username or password";
            return RequestStatus.WrongPassword;
        }
        catch (RequestFailedException ex)
        {
            // Log the exact ErrorCode so you can inspect it in the Unity Console
            Debug.LogError($"Request failed: {ex.Message} (Code: {ex.ErrorCode})");

            // Common Unity Auth HTTP/Request error codes for bad credentials or invalid input
            if (ex.ErrorCode == AuthenticationErrorCodes.InvalidParameters ||
                ex.Message.Contains("Invalid username or password", System.StringComparison.OrdinalIgnoreCase) ||
                ex.Message.Contains("401"))
            {
                
                errorLabel.gameObject.SetActive(true);
                errorLabel.text = "wrong username or password";
                ShiftSession.username = loginUsernameInput.text; // Store the username in ShiftSession
                return RequestStatus.WrongPassword;
            }

            errorLabel.gameObject.SetActive(true);
            errorLabel.text = "network error";
            return RequestStatus.NetworkError;
        }
        Debug.Log($"signed in successfully! Player ID: {AuthenticationService.Instance.PlayerId}");
        ShiftSession.username = loginUsernameInput.text; // Store the username in ShiftSession
        errorLabel.text = "";
        errorLabel.gameObject.SetActive(false);
        return RequestStatus.Success;
    }

    // פונקציה לכפתור התנתקות (Sign Out)
    public void SignOut()
    {
        AuthenticationService.Instance.SignOut();
        Debug.Log("Signed out successfully.");
    }
}
