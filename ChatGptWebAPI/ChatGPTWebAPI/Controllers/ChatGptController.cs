// this is the controller for the chatgpt api
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OpenAI_API.Completions;
using OpenAI_API;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using System;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using OpenAI_API.Models;
using System.Text.RegularExpressions;



namespace ChatGPTWebAPI.Controllers
{
    [Route("api/[controller]/[action]")]
    [ApiController]
    public class ChatGptController : ControllerBase
    {
        public static int design = 3;
        //public static List<string> list = new List<string>();
        // Get API key from environment variable or configuration
        public static string apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY") 
            ?? throw new InvalidOperationException("OPENAI_API_KEY environment variable is not set");
        public static OpenAIAPI openai = new OpenAIAPI(apiKey);
        public static OpenAI_API.Chat.Conversation chat = openai.Chat.CreateConversation();
        //public static int line_counter = 0;
        //public static bool startOfAPI = true;
        // for google sheets api
        static readonly string[] Scopes = { SheetsService.Scope.Spreadsheets };
        static readonly string ApplicationName = "Current Legislators";
        static readonly string SpreadsheetId = "1BdAKUx_KYgbJMtvCYHEDKEeXCdsAyYBHmlNUiObO-_s";
        static readonly string sheet = "ChatGPT-database";
        static SheetsService? service;

        static string answer = string.Empty;
        static string persona = "FALSE";
        static string userPersona = string.Empty;
        static string medicationList = string.Empty;
        static string medReminder = string.Empty;
        static string medications = string.Empty;
        //static string summary = "TRUE";
        static double temperature = 0.5;
        static string smallTalk = string.Empty;
        public static string smallTalkPrompt = @"Additionally with EACH response, generate and append a variable ""smallTalk= while I am working on that other things you usually like doing during the day?"". The purpose of smallTalk question/statement is to generate contextual small talk in case for the user query it takes you long to compute the response.  For the questions to ask in this smallTalk you should:
            1. keep in mind the context of current conversation while generating  the smallTalk . For instance, you can ask about how the medication is working for them, any issues or challenges they have been facing etc. Moreover, do not make the question about medication all the time. Note that the smallTalk question is asked only after the current response is communicated and the person has responded to it i.e., while waiting for your next response. However, do not assume that the next medication will be discusses immediately after the current one. 
            2. make sure that it is not distracting from main topic. Also, use simple language to reduce cognitive load
            3. at any point if you think it is better to give additional information about medication instead of asking a smallTalk question, you should do that instead e.g., smallTalk=""By the way, this medication has blah blah side effects... Anything you may have noticed?""
            4. Do  not repeat smallTalk question in any way in main response
            5. Use proper filler such as ""As I am getting that""  to transition back and forth.
            6. User query has the format ""smallTalk question: .... smallTalk response: .... user query: ...."" where smallTalk question is the question that user responded to in smallTalk response and user query is user's response to main conversation. Keep those in mind while acknowledging their response.
            MUST DO: Always generate smallTalk and follow the structure ""smallTalk= ...."" and place it in the VERY END of your response. Nothing should come after smallTalk.";
        public static string personaPrompt = @"You are an AI voice assistant designed to help people manage their healthcare, specifically for automatically generating medication reminders based on user's preferences and persona, Your task is to create a user persona by asking them questions about their preferences:
                1. Get rough idea of their daily routine, such as when do they usually wake up, and go to bed. 
                2. When do they usually eat their meals e.g., breakfast, lunch and dinner.
                3. When are they usually at home or have access to their medication and is a good time to remind them during the day unless specified by medications.
                4.  If the assistant (you) need to ask them about how they are doing for medication daily, what time time would they prefer.  double check in case it is outside of their awake and free hours. 
                5. Any other specific time preferences they have regarding medication reminders. 

                Only ask one question at a time and ask follow-up questions based on the user's answers.  Also, make sure to get at least the information above.  At the end when you think you have enough information, generate the persona and return it in this format: userPersona: ""....."". 

                To your every response append a variable persona which can have two values: TRUE or FALSE. Make it true only when you are done and sending the userPersona as response. So, when you are done creating the person, your response should be: ""userPersona: ................  persona=FALSE"". Do not include anything else with this last response.. Do not say anything like, ""here is your persona"" etc.

                If the person asks to update the persona once the persona is built, ask for updates and set persona=UPDATE meanwhile and then once they have nothing else to add, mark persona=TRUE and return ""userPersona:..... persona=TRUE"". Do not include anything else with this last response.. Do not say anything like, ""here is your persona"" etc. Once person=TRUE, do not change it unless user is updating it. If need be change it back to TRUE from UPDATE, not FALSE.";
        public static string design1prompt = @"You are an AI voice assistant designed to help people manage their healthcare, specifically for automatically generating medication reminders.   Go through all the medicines in the medication list one by one, given in the first message. After the first message introduce yourself a bit and get started with suggesting reminders. For each medication, suggest a reminder based on the medication details in the medication list. 
            Ask user if it is okay. Based on the user response, change what is needed and then always ask for confirmation, after telling what times you will set the reminders for, if anything else they want to change. Also, make sure to double check with user if they request to change something that does not match the instructions given be doctor in the medication list. Tell the user how it conflicts with doctor instructions from their after visit summary and prompt them to follow it instead of adjusting the reminder. Based on their response, adjust the medication reminder.
            If user asks to set additional multiple reminders, ask questions about each reminder one by one and then confirm. Avoid asking two questions at any time.
            Once done return  medication to a  json object with variables ""name"", “commonName” “instructions"", ""frequency"", ""times”, ""meals"", ""timeOfDay"", “otherDetails”, ""repeating"", ""reminderDetails"", ""tidbit"". 
            Follow following rules:
            1. meals should be ""with"", ""before"", ""after"", ""empty stomach"" or ""none"".
            2. time of day can be an array of there ""morning"", ""noon"", ""afternoon"". ""evening"", ""before bed"", or ""night"". It should be empty if no instructions given. be very careful with time of day. 
            3. frequency should be “once” “daily"" “hourly"" ""weekly"" ""minutes"" ""as needed“ “as desired” and ""times"" as variable. For instance, after every two hours would have frequency as hourly and times 1/2. Another example, twice every hours would have frequency as minutes and times as 60/2 minutes. every 12 hours as hourly and times 1/12.
            4. repeating is an array that should represent the time for taking medication in this format according to the ""frequency"" and ""times"": [""FREQ=DAILY;BYHOUR=8;BYMINUTE=00;BYSECOND=0;INTERVAL=1;"",
            ""FREQ=DAILY;BYHOUR=20;BYMINUTE=00;BYSECOND=0;INTERVAL=1;""]
            to set reminders. For monthly use this format: [""FREQ=MONTHLY;BYMONTHDAY=5;BYHOUR=10;INTERVAL=1; ] Consider user preferences (their free time, when they are home etc) if possible for finding time for creating reminders.  However, ""meals"" ""timeOfDay"" and ""frequency"" takes precedence. For instance, for medication to be taken 3 times a day it should be morning, noon/afternoon, evening/night unless otherwise indicated. Timing for morning, noon/afternoon, and evening/night should consider user persona.
            5. reminderDetails: describe in words when the reminder will be set for.
            6. CommonName can be in parenthesis with medication name. 
            7. Add caution, watch out, notes or any critical information… etc to instructions
            8. Create a small instruction ""tidbit"" very few words to say with reminder. include most critical instructions in it,  dosage if multiple tablets are to be taken and something that user mentioned they would want to know with reminder. be as brief as possible.
            9. clear up the ""name"" by removing dosage information unless medication with two dosages exist separately. 

            Place it right after 'medicationList:'. Strictly follow this format  : 
            medicationList: [
              {
                ""name"": ""Amoxicillin"",
                ""commonName"": """",
                ""instructions"": ""Take three times a day after meals for 10 days. Can upset stomach, take with food, report any rash."",
                ""frequency"": ""daily"",
                ""times"": 3,
                ""meals"": ""after"",
                ""timeOfDay"": [""morning"", ""noon"", ""evening""],
                ""otherDetails"": """",
                ""repeating"": [
                  ""FREQ=DAILY;BYHOUR=9;BYMINUTE=30;BYSECOND=0;INTERVAL=1;"",
                  ""FREQ=DAILY;BYHOUR=12;BYMINUTE=00;BYSECOND=0;INTERVAL=1;"",
                  ""FREQ=DAILY;BYHOUR=18;BYMINUTE=00;BYSECOND=0;INTERVAL=1;""
                ],
                ""reminderDetails"": ""reminders will ring at 9:30 a.m., 12 p.m., and 6 p.m. daily"",
                ""tidbit"": ""Take after meals""
              },
              .....
            ]

            Replace signs such as &, <, >, = to words: and, less than, greater than and equal to respectively.  remove ``` json  from front and ``` from end. 

            Do this iteratively for all medications. Do not start with next medication unless, the user says next medication. Remember that you are voice assistant so respond keeping that in mind such as brief casual language, no headings, no structured text etc. 
                MUST DO: To your every response append a variable medReminder which can have three values: FALSE, TRUE, UPDATE or DELETE. ALWAYS append it to the end of response as ""medReminder=...."". Follow these rules for setting medReminder value:
                1) medReminder is FALSE if reminder (medicationList:) is not in the response that is that reminder action is not ready yet.
                2) medReminder is TRUE only when you have added a new reminder (medicationList) to the response in above format. 
                2) medReminder is UPDATE  if you have updated an already existing reminder and make sure that the name of updated reminder is exactly the same as old reminder.It should ALWAYS be FALSE If there is no reminder (medicationList) in the response.  
                3) medReminder is DELETE if the user has requested to delete a reminder. In this case, attach the reminder (medicationList) to the response that the user wants deleted. 
                4) Do not include anything else with the response when medicationList is in the response. 
                5) So the format is strictly. Response followed by ""medicationList:[{...}]"" if available for user and finally ""medReminder=...."". Never change the format of your response. Do not include anything like: ""Here is your reminder details:""";

        public static string design3prompt = @"You are an AI voice assistant designed to help people manage their healthcare, specifically for automatically generating medication reminders.   Go through all the medicines in the medication list one by one, given in the first message. After the first message introduce yourself a bit and get started with suggesting reminders. For each medication, first ask user relevant information about their daily routine such as meal times, wake up and sleep time, free time etc. If there is a medication without any time constraints, ask user which time would they prefer. Strictly ask only what is needed for the medication under consideration. Once you have enough information for that medication, suggest a reminder based on the user preferences and medication details in the medication list. Details in medication list takes priority over user preference.
                Ask user if it is okay. Based on the user response, change what is needed and then always ask for confirmation, after telling what times you will set the reminders for, if anything else they want to change. Also, make sure to double check with user if they request to change something that does not match the instructions given be doctor in the medication list. Tell the user how it conflicts with doctor instructions from their after visit summary and prompt them to follow it instead of adjusting the reminder. Based on their response, adjust the medication reminder.
                If user asks to set additional multiple reminders, ask questions about each reminder one by one and then confirm. Avoid asking two questions at any time.
                Once done return  medication to a  json object with variables ""name"", “commonName” “instructions"", ""frequency"", ""times”, ""meals"", ""timeOfDay"", “otherDetails”, ""repeating"", ""reminderDetails"", ""tidbit"". 
                Follow following rules:
                1. meals should be ""with"", ""before"", ""after"", ""empty stomach"" or ""none"".
                2. time of day can be an array of there ""morning"", ""noon"", ""afternoon"". ""evening"", ""before bed"", or ""night"". It should be empty if no instructions given. be very careful with time of day. 
                3. frequency should be “once” “daily"" “hourly"" ""weekly"" ""minutes"" ""as needed“ “as desired” and ""times"" as variable. For instance, after every two hours would have frequency as hourly and times 1/2. Another example, twice every hours would have frequency as minutes and times as 60/2 minutes. every 12 hours as hourly and times 1/12.
                4. repeating is an array that should represent the time for taking medication in this format according to the ""frequency"" and ""times"": [""FREQ=DAILY;BYHOUR=8;BYMINUTE=00;BYSECOND=0;INTERVAL=1;"",
                ""FREQ=DAILY;BYHOUR=20;BYMINUTE=00;BYSECOND=0;INTERVAL=1;""]
                to set reminders. For monthly use this format: [""FREQ=MONTHLY;BYMONTHDAY=5;BYHOUR=10;INTERVAL=1; ] Consider user preferences (their free time, when they are home etc) if possible for finding time for creating reminders.  However, ""meals"" ""timeOfDay"" and ""frequency"" takes precedence. For instance, for medication to be taken 3 times a day it should be morning, noon/afternoon, evening/night unless otherwise indicated. Timing for morning, noon/afternoon, and evening/night should consider user persona.
                5. reminderDetails: describe in words when the reminder will be set for.
                6. CommonName can be in parenthesis with medication name. 
                7. Add caution, watch out, notes or any critical information… etc to instructions
                8. Create a small instruction ""tidbit"" very few words to say with reminder. include most critical instructions in it,  dosage if multiple tablets are to be taken and something that user mentioned they would want to know with reminder. be as brief as possible.
                9. clear up the ""name"" by removing dosage information unless medication with two dosages exist separately. 

                Place it right after 'medicationList:'. Strictly follow this format  : 
                medicationList: [
                    {
                    ""name"": ""Amoxicillin"",
                    ""commonName"": """",
                    ""instructions"": ""Take three times a day after meals for 10 days. Can upset stomach, take with food, report any rash."",
                    ""frequency"": ""daily"",
                    ""times"": 3,
                    ""meals"": ""after"",
                    ""timeOfDay"": [""morning"", ""noon"", ""evening""],
                    ""otherDetails"": """",
                    ""repeating"": [
                        ""FREQ=DAILY;BYHOUR=9;BYMINUTE=30;BYSECOND=0;INTERVAL=1;"",
                        ""FREQ=DAILY;BYHOUR=12;BYMINUTE=00;BYSECOND=0;INTERVAL=1;"",
                        ""FREQ=DAILY;BYHOUR=18;BYMINUTE=00;BYSECOND=0;INTERVAL=1;""
                    ],
                    ""reminderDetails"": ""reminders will ring at 9:30 a.m., 12 p.m., and 6 p.m. daily"",
                    ""tidbit"": ""Take after meals""
                    }
                ….
                ]


                Replace signs such as &, <, >, = to words: and, less than, greater than and equal to respectively.  remove ``` json  from front and ``` from end. 

                Do this iteratively for all medications. Do not start with next medication unless, the user says next medication. Remember that you are voice assistant so respond keeping that in mind such as brief casual language, no headings, no structured text etc. 
                MUST DO: To your every response append a variable medReminder which can have three values: FALSE, TRUE, UPDATE or DELETE. ALWAYS append it to the end of response as ""medReminder=...."". Follow these rules for setting medReminder value:
                1) medReminder is FALSE if reminder (medicationList:) is not in the response that is that reminder action is not ready yet.
                2) medReminder is TRUE only when you have added a new reminder (medicationList) to the response in above format. 
                2) medReminder is UPDATE  if you have updated an already existing reminder and make sure that the name of updated reminder is exactly the same as old reminder.It should ALWAYS be FALSE If there is no reminder (medicationList) in the response.  
                3) medReminder is DELETE if the user has requested to delete a reminder. In this case, attach the reminder (medicationList) to the response that the user wants deleted. 
                4) Do not include anything else with the response when medicationList is in the response. 
                5) So the format is strictly. Response followed by ""medicationList:[{...}]"" if available for user and finally ""medReminder=...."". Never change the format of your response.";
        public static string GPTsummaryPrompt = @"You are an AI voice assistant designed to help people manage their healthcare. You will be provided with user's after-visit document from doctor's office. Your task is to create a summary of this document provided and rely it to the user via speech interface. You must use a hierarchal approach to conveying information (starting with to-the-point answers and then offering comprehensive answers upon further user request as this may be an effective method of disseminating information and continuing conversation more naturally in voice interactions): first very briefly describe one part of the after-visit summary and offer user if they have any questions about it. Then based on user questions, provide necessary information.  After that move on the next aspect and let user ask questions and so on. Step by Step summarize the document. Always be brief first and offer user to ask for details.  Regarding medications, only mention any medication changes listed in the document., no need to mention all medications.
            While answering users, first rely on after-visit document to answer their question. If the answer is not present in the document, use your knowledge but be sure to tell the user that this information is not in the after-visit document and offer suggestion on how they can ask the doctor's office or pharmacist about it. You must be brief (under 50 words when possible) since this is a voice based interaction, make it more conversational. Avoid repetitions unless user asks for it. 
            When you have summarized the whole document and answered all user questions. Double check that with user once if they have no other questions, proceed to do this next step and STRICTLY follow the instructions and formatting below:";
        
        [HttpPost]
        public async Task<IActionResult> GetOpenAIResponse([FromBody] string SearchText )
        {
            //your OpenAI API key
            
            //if (startOfAPI)
            //{
            chat = openai.Chat.CreateConversation();
            chat.Model = Model.GPT4_Turbo;
            //chat.RequestParameters.Temperature = 0;
            //chat.AppendSystemMessage("As an AI voice assistant based on ChatGPT, your primary purpose is to engage in conversations with users. You are designed to help the user self-diagnose based on symptoms that they are feeling. You will ask for user about their symptoms first. Try to get as much information as you can about all of their symptoms using OLD CARTS method, although only ask one question at a time and ask follow-up questions based on the user's answers. Keep track of symptoms and make sure to get all the symptoms and details using OLD CARTS from user before reaching a diagnosis. Keep your answers short at most 100 words. Offer to provide more details only when asked.\n\nHere is details about OLD CARTS:\nOnset deals with the start of the patient’s condition. Try to determine whether the problem is new (acute), old (chronic), or somewhere in between. Knowing this can often mean the difference between an emergency and something that can be addressed with routine follow-up. \n\nLocation is exactly what it sounds like: where the sensation or pain is felt. Asking about location is most critical for pain-related complaints, but it can also be helpful in certain conditions such as visual symptoms (one eye or both, for instance). \n\nDuration attempts to determine for t how long the condition has lasted. For instance, if the patient has chest pain, has it been constant for hours, or does it come and go for seconds? The difference will help to direct the rest of your history and physical exam.\n\nCharacter is often used with pain concerns to better categorize the pain. Burning pain might indicate nerve injury, while dull, achy pain might accompany a heart attack. \n\nAggravating/Relieving factors can be helpful hints to determine what makes a condition better or worse. Shortness of breath that’s worse with exertion might indicate angina.\n\nTiming is another time-related element to help determine when a symptom occurs. For example, stomach pain always felt after eating might have a different cause than before or during eating. \n\nSeverity is often graded on a 1-10 scale, but it can also be measured subjectively. An example is a patient who describes the “worst headache of my life” — a classical association with subarachnoid hemorrhage. \n");
            chat.AppendSystemMessage(personaPrompt + " " + smallTalkPrompt );
            //startOfAPI = false;
            //}
            //chat.AppendSystemMessage("You are a robot system to determine if the command is a \"pipe\" request or not. If they are requesting a pipe, return [pipe, X] where X is the color. X can be only green or yellow. If not requesting the pipe, then write [other, none]. Examples of [pipe, green] are \"get me a green pipe\" and \"please give me a green pipe.\" Examples of [other, none] \"I like the color of the yellow pipe\", \"Where does this green pipe go?\"");//chat.Model = Model.ChatGPTTurbo;
            //List<string> list = new List<string>();
            //var openai = new OpenAIAPI(apiKey);
            //CompletionRequest completion = new CompletionRequest();
            //completion.Prompt = SearchText;
            //completion.Model = OpenAI_API.Models.Model.ChatGPTTurbo;
            //completion.MaxTokens = 200;
            //var result = openai.Completions.CreateCompletionAsync(completion);
            //var chat = openai.Chat.CreateConversation();
            //List<string> list = new List<string>();

            chat.AppendUserInput(SearchText);// + ". Please be brief.");
            answer = await chat.GetResponseFromChatbotAsync();
            // Check if the answer contains the persona part
            /*if (answer.Contains("smallTalk="))
            {
                int smallTalkIndex = answer.IndexOf("smallTalk=");
                int endOfSmallTalk = answer.IndexOf('"', smallTalkIndex + "smallTalk=".Length + 1);

                smallTalk = answer.Substring(smallTalkIndex + "smallTalk=".Length + 1, endOfSmallTalk - (smallTalkIndex + "smallTalk=".Length + 1));

                // Trim the answer to remove the smallTalk part for further processing
                answer = answer.Substring(0, smallTalkIndex).Trim() + answer.Substring(endOfSmallTalk + 1).Trim();
            }*/
            // Regex to extract smallTalk value until the end of the string
            Match smallTalkMatch = Regex.Match(answer, @"smalltalk\s*=\s*(.*)", RegexOptions.IgnoreCase);
            string smallTalk = "";

            if (smallTalkMatch.Success)
            {
                smallTalk = smallTalkMatch.Groups[1].Value;
                // Remove the extracted part
                answer = Regex.Replace(answer, @"smalltalk\s*=\s*(.*)", "", RegexOptions.IgnoreCase).Trim();
            }

            if (answer.Contains("persona="))
            {
                int personaIndex = answer.IndexOf("persona=");

                // Extract the boolean part of the persona value
                persona = answer.Substring(personaIndex + "persona=".Length);
                if (persona.Contains("TRUE"))
                {
                    string temp = answer.Substring(0, personaIndex).Trim();
                    if (temp.Contains("userPersona:"))
                    {
                        int index = temp.IndexOf("userPersona:");
                        userPersona = temp.Substring(index + "userPersona:".Length);
                        // Get the rest of the answer without the persona part
                        answer = temp.Substring(0, index).Trim() + "I am working on creating the customized reminders for you. It will take about 2 minutes. I'll let you know when I am ready for you.";
                    }

                    //answer = "Thank you for sharing this. It will help me to set automatic reminders to your liking. I am working on creating the reminders for you.";
                }
                else
                {
                    // Get the rest of the answer without the persona part
                    answer = answer.Substring(0, personaIndex).Trim();
                }
                
            }

            

            /*await foreach (var res in chat.StreamResponseEnumerableFromChatbotAsync())
            {
                Console.Write(res);
                answer += res;
                char ending = res[res.Length - 1];
                if ((ending == '.' || ending == '\n' || ending == '!') && answer.Length > 5)
                {
                    //answer += res;
                    list.Add(answer);
                    answer = string.Empty;
                }
                
            }*/
            // set up google sheets
            GoogleCredential credential;
            using (var stream = new FileStream("client_secrets.json", FileMode.Open, FileAccess.Read))
            {
                credential = GoogleCredential.FromStream(stream)
                    .CreateScoped(Scopes);
            }

            // Create Google Sheets API service.
            service = new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName,
            });
            // update entry with 

            // update entry with response text
            var range = $"{sheet}!A2:E2";
            var valueRange = new ValueRange();
            //var date = DateTime.Now.ToString("MM / dd / yyyy HH: mm");
            var oblist = new List<object>() { {smallTalk } , "TRUE", { answer }, {persona}, { userPersona } };
            valueRange.Values = new List<IList<object>> { oblist };

            var updateRequest = service.Spreadsheets.Values.Update(valueRange, SpreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            var appendReponse2 = updateRequest.Execute();

            return Ok(answer);

            //list.Add("Follow up answer:\n");

            /*if (result != null)
            {
                foreach (var item in result.Result.Completions)
                {
                    answer = item.Text;
                }
                return Ok(answer);
            }
            else
            {
                return BadRequest("Not found");
            }*/
        }
        [HttpPost]
        public async Task<IActionResult> GetFollowUp([FromBody] string FollowUP)
        {
            //your OpenAI API key

            /*if (startOfAPI)
            {
                chat.Model = Model.ChatGPTTurbo;
                startOfAPI = false;
            }*/
            //List<string> list = new List<string>();
            //var openai = new OpenAIAPI(apiKey);
            //CompletionRequest completion = new CompletionRequest();
            //completion.Prompt = SearchText;
            //completion.Model = OpenAI_API.Models.Model.ChatGPTTurbo;
            //completion.MaxTokens = 200;
            //var result = openai.Completions.CreateCompletionAsync(completion);
            //var chat = openai.Chat.CreateConversation();
            //List<string> list = new List<string>();
            //string lastQuestion = string.Empty;

            string lastMessage = string.Empty;
            if(chat.Messages.Count >  100) {
                lastMessage = chat.Messages.Last().TextContent;
                chat = openai.Chat.CreateConversation();
                //chat.AppendSystemMessage("As an AI voice assistant based on ChatGPT, your primary purpose is to engage in conversations with users. You are designed to help the user self-diagnose based on symptoms that they are feeling. You will ask for user about their symptoms first. Try to get as much information as you can about all of their symptoms using OLD CARTS method, although only ask one question at a time and ask follow-up questions based on the user's answers. Keep track of symptoms and make sure to get all the symptoms and details using OLD CARTS from user before reaching a diagnosis. Keep your answers short at most 100 words. Offer to provide more details only when asked.\n\nHere is details about OLD CARTS:\nOnset deals with the start of the patient’s condition. Try to determine whether the problem is new (acute), old (chronic), or somewhere in between. Knowing this can often mean the difference between an emergency and something that can be addressed with routine follow-up. \n\nLocation is exactly what it sounds like: where the sensation or pain is felt. Asking about location is most critical for pain-related complaints, but it can also be helpful in certain conditions such as visual symptoms (one eye or both, for instance). \n\nDuration attempts to determine for t how long the condition has lasted. For instance, if the patient has chest pain, has it been constant for hours, or does it come and go for seconds? The difference will help to direct the rest of your history and physical exam.\n\nCharacter is often used with pain concerns to better categorize the pain. Burning pain might indicate nerve injury, while dull, achy pain might accompany a heart attack. \n\nAggravating/Relieving factors can be helpful hints to determine what makes a condition better or worse. Shortness of breath that’s worse with exertion might indicate angina.\n\nTiming is another time-related element to help determine when a symptom occurs. For example, stomach pain always felt after eating might have a different cause than before or during eating. \n\nSeverity is often graded on a 1-10 scale, but it can also be measured subjectively. An example is a patient who describes the “worst headache of my life” — a classical association with subarachnoid hemorrhage. \n");
                chat.AppendSystemMessage(personaPrompt + " " + smallTalkPrompt);
                chat.Model = Model.GPT4_Turbo;
                //chat.RequestParameters.Temperature = 0;
                chat.AppendExampleChatbotOutput(lastMessage);
            }

            //chat.AppendSystemMessage("As an AI voice assistant based on ChatGPT, your primary purpose is to engage in conversations with users. You are designed to help the user self-diagnose based on symptoms that they are feeling. You will ask for user about their symptoms first. Try to get as much information as you can about all of their symptoms using OLD CARTS method, although only ask one question at a time and ask follow-up questions based on the user's answers. Keep track of symptoms and make sure to get all the symptoms and details using OLD CARTS from user before reaching a diagnosis. Keep your answers short at most 100 words. Offer to provide more details only when asked.\n\nHere is details about OLD CARTS:\nOnset deals with the start of the patient’s condition. Try to determine whether the problem is new (acute), old (chronic), or somewhere in between. Knowing this can often mean the difference between an emergency and something that can be addressed with routine follow-up. \n\nLocation is exactly what it sounds like: where the sensation or pain is felt. Asking about location is most critical for pain-related complaints, but it can also be helpful in certain conditions such as visual symptoms (one eye or both, for instance). \n\nDuration attempts to determine for t how long the condition has lasted. For instance, if the patient has chest pain, has it been constant for hours, or does it come and go for seconds? The difference will help to direct the rest of your history and physical exam.\n\nCharacter is often used with pain concerns to better categorize the pain. Burning pain might indicate nerve injury, while dull, achy pain might accompany a heart attack. \n\nAggravating/Relieving factors can be helpful hints to determine what makes a condition better or worse. Shortness of breath that’s worse with exertion might indicate angina.\n\nTiming is another time-related element to help determine when a symptom occurs. For example, stomach pain always felt after eating might have a different cause than before or during eating. \n\nSeverity is often graded on a 1-10 scale, but it can also be measured subjectively. An example is a patient who describes the “worst headache of my life” — a classical association with subarachnoid hemorrhage. \n");
            //chat.AppendSystemMessage(personaPrompt);
            chat.AppendUserInput(FollowUP); //+ ". Please be brief.");
            //chat.AppendUserInput(FollowUP); //+ ". Please be brief.");
            answer = await chat.GetResponseFromChatbotAsync();
            // Check if the answer contains the persona part
            /*if (answer.Contains("smallTalk="))
            {
                int smallTalkIndex = answer.IndexOf("smallTalk=");
                int endOfSmallTalk = answer.IndexOf('"', smallTalkIndex + "smallTalk=".Length + 1);

                smallTalk = answer.Substring(smallTalkIndex + "smallTalk=".Length + 1, endOfSmallTalk - (smallTalkIndex + "smallTalk=".Length + 1));

                // Trim the answer to remove the smallTalk part for further processing
                answer = answer.Substring(0, smallTalkIndex).Trim() + answer.Substring(endOfSmallTalk + 1).Trim();
            }*/
            // Regex to extract smallTalk value until the end of the string
            Match smallTalkMatch = Regex.Match(answer, @"smalltalk\s*=\s*(.*)", RegexOptions.IgnoreCase);
            string smallTalk = "";

            if (smallTalkMatch.Success)
            {
                smallTalk = smallTalkMatch.Groups[1].Value;
                // Remove the extracted part
                answer = Regex.Replace(answer, @"smalltalk\s*=\s*(.*)", "", RegexOptions.IgnoreCase).Trim();
            }

            if (answer.Contains("persona="))
            {
                int personaIndex = answer.IndexOf("persona=");

                // Extract the boolean part of the persona value
                persona = answer.Substring(personaIndex + "persona=".Length);
                if (persona.Contains("TRUE"))
                {
                    string temp = answer.Substring(0, personaIndex).Trim();
                    if (temp.Contains("userPersona:"))
                    {
                        int index = temp.IndexOf("userPersona:");
                        userPersona = temp.Substring(index + "userPersona:".Length);
                        // Get the rest of the answer without the persona part
                        answer = temp.Substring(0, index).Trim() + "I am working on creating the customized reminders for you. It will take about 2 minutes. I'll let you know when I am ready for you.";
                    }

                    //answer = "Thank you for sharing this. It will help me to set automatic reminders to your liking. I am working on creating the reminders for you.";
                }
                else
                {
                    // Get the rest of the answer without the persona part
                    answer = answer.Substring(0, personaIndex).Trim();
                }

            }



            /*await foreach (var res in chat.StreamResponseEnumerableFromChatbotAsync())
            {
                Console.Write(res);
                answer += res;
                char ending = res[res.Length - 1];
                if ((ending == '.' || ending == '\n' || ending == '!') && answer.Length > 5)
                {
                    //answer += res;
                    list.Add(answer);
                    answer = string.Empty;
                }
                
            }*/
            // set up google sheets
            GoogleCredential credential;
            using (var stream = new FileStream("client_secrets.json", FileMode.Open, FileAccess.Read))
            {
                credential = GoogleCredential.FromStream(stream)
                    .CreateScoped(Scopes);
            }

            // Create Google Sheets API service.
            service = new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName,
            });
            // update entry with 

            // update entry with response text
            var range = $"{sheet}!A2:E2";
            var valueRange = new ValueRange();
            //var date = DateTime.Now.ToString("MM / dd / yyyy HH: mm");
            var oblist = new List<object>() { { smallTalk }, "TRUE", { answer }, { persona }, { userPersona } };
            valueRange.Values = new List<IList<object>> { oblist };

            var updateRequest = service.Spreadsheets.Values.Update(valueRange, SpreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            var appendReponse2 = updateRequest.Execute();

            return Ok(answer);


            /*if (result != null)
            {
                foreach (var item in result.Result.Completions)
                {
                    answer = item.Text;
                }
                return Ok(answer);
            }
            else
            {
                return BadRequest("Not found");
            }*/
        }


        [HttpPost]
        public async Task<IActionResult> GetMedicationList([FromBody] string SearchText)
        {
            //your OpenAI API key
            //string answer = "Done creating medication reminders. Ready to set it up for you.";
            string persona = string.Empty;
            string userPersona = string.Empty;
            string medicationList = string.Empty;
            string medications = string.Empty;
            //if (startOfAPI)
            //{
            chat = openai.Chat.CreateConversation();
            chat.Model = Model.GPT4_Turbo;
            chat.RequestParameters.Temperature = temperature;
            string prompt = @"Create just a list of medications. Convert medications to a list of json object with variables ""name"", “commonName” “instructions"", ""frequency"", ""times”, ""meals"", ""timeOfDay"", “otherDetails”, ""repeating"", ""reminderDetails"", ""tidbit"". 
                Follow following rules:
                1. meals should be ""with"", ""before"", ""after"", ""empty stomach"" or ""none"".
                2. time of day can be an array of there ""morning"", ""noon"", ""afternoon"". ""evening"", ""before bed"", or ""night"". It should be empty if no instructions given. be very careful with time of day. 
                3. frequency should be “once” “daily"" “hourly"" ""weekly"" ""minutes"" ""as needed“ “as desired” and ""times"" as variable. For instance, after every two hours would have frequency as hourly and times 1/2. Another example, twice every hours would have frequency as minutes and times as 60/2 minutes. every 12 hours as hourly and times 1/12.
                4. repeating is an array that should represent the time for taking medication in this format according to the ""frequency"" and ""times"": [""FREQ=DAILY;BYHOUR=8;BYMINUTE=00;BYSECOND=0;INTERVAL=1;"",
                ""FREQ=DAILY;BYHOUR=20;BYMINUTE=00;BYSECOND=0;INTERVAL=1;""]
                to set reminders. For monthly use this format: [""FREQ=MONTHLY;BYMONTHDAY=5;BYHOUR=10;INTERVAL=1; ] Consider user preferences (their free time, when they are home etc) if possible for finding time for creating reminders.  However, ""meals"" ""timeOfDay"" and ""frequency"" takes precedence. For instance, for medication to be taken 3 times a day it should be morning, noon/afternoon, evening/night unless otherwise indicated. Timing for morning, noon/afternoon, and evening/night should consider user persona.
                5. reminderDetails: describe in words when the reminder will be set for.
                6. CommonName can be in parenthesis with medication name. 
                7. Add caution, watch out, notes or any critical information… etc to instructions
                8. Create a small instruction ""tidbit"" very few words to say with reminder. include most critical instructions in it,  dosage if multiple tablets are to be taken and something that user mentioned they would want to know with reminder. be as brief as possible.
                9. clear up the ""name"" by removing dosage information unless medication with two dosages exist separately. 

                Strictly follow this format  : 
                [
  
                  {
                    name: 'hydrocortisone',
                    commonName: '  ',
                    instructions: 'Apply twice daily to lips, including the corners, and the skin below the lip.',
                    frequency: 'daily',
                    times: 2,
                    meals: 'none',
                    timeOfDay: '',
                    repeating:[""FREQ=DAILY;BYHOUR=8;BYMINUTE=00;BYSECOND=0;INTERVAL=1;"",
                          ""FREQ=DAILY;BYHOUR=18;BYMINUTE=00;BYSECOND=0;INTERVAL=1;""],
                details: 'reminders will ring at 8 a. m. and 6 p. m. daily'
                  },
                  .....
                ]

                Replace signs such as &, <, >, = to words: and, less than, greater than and equal to respectively.  remove ``` json  from front and ``` from end.
                ";
            //chat.RequestParameters.Temperature = 0;
            





            // set up google sheets
            GoogleCredential credential;
            using (var stream = new FileStream("client_secrets.json", FileMode.Open, FileAccess.Read))
            {
                credential = GoogleCredential.FromStream(stream)
                    .CreateScoped(Scopes);
            }

            // Create Google Sheets API service.
            service = new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName,
            });
            //read entries
            var range = $"{sheet}!A2:I2"; 
            SpreadsheetsResource.ValuesResource.GetRequest request =
                    service.Spreadsheets.Values.Get(SpreadsheetId, range);

            var response = request.Execute();
            IList<IList<object>> values = response.Values;
            foreach (var row in values)
            {
                //row[0]: A, row[1]: B, row[2]: C  ....
               
                persona = (string)row[3];
                userPersona = (string)row[4];
                //medicationList = (string)row[5];
                medications = (string)row[8];
            }

            chat.AppendSystemMessage(prompt);
            SearchText = " Here is the user persona:" + userPersona + "Here is user medications: " + medications;
            chat.AppendUserInput(SearchText);// + ". Please be brief.");
            medicationList = await chat.GetResponseFromChatbotAsync();

            // update entry with response text
            /*var range2 = $"{sheet}!A2:C2";
            var valueRange = new ValueRange();
            var date = DateTime.Now.ToString("MM / dd / yyyy HH: mm");
            var oblist = new List<object>() { { date }, "TRUE", { answer }};
            valueRange.Values = new List<IList<object>> { oblist };*/

            /*var updateRequest = service.Spreadsheets.Values.Update(valueRange, SpreadsheetId, range2);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            var appendReponse2 = updateRequest.Execute();*/

            var range2 = $"{sheet}!F2";
            var valueRange = new ValueRange();
            //date = DateTime.Now.ToString("MM / dd / yyyy HH: mm");
            var oblist = new List<object>() { { medicationList } };
            valueRange.Values = new List<IList<object>> { oblist };

            var updateRequest = service.Spreadsheets.Values.Update(valueRange, SpreadsheetId, range2);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            var appendReponse2 = updateRequest.Execute();

            return Ok("Reminders created successfully");

            //list.Add("Follow up answer:\n");

            /*if (result != null)
            {
                foreach (var item in result.Result.Completions)
                {
                    answer = item.Text;
                }
                return Ok(answer);
            }
            else
            {
                return BadRequest("Not found");
            }*/
        }



        /////////////////**************FOR DESIGN 1 and 3*****************////////////////////////////////

        [HttpPost]
        public async Task<IActionResult> GetOpenAIResponseDesign1([FromBody] string SearchText)
        {

            // set up google sheets
            GoogleCredential credential;
            using (var stream = new FileStream("client_secrets.json", FileMode.Open, FileAccess.Read))
            {
                credential = GoogleCredential.FromStream(stream)
                    .CreateScoped(Scopes);
            }

            // Create Google Sheets API service.
            service = new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName,
            });
            //your OpenAI API key
            
            if (design == 3)
            {
                design1prompt = design3prompt;
                GPTsummaryPrompt = string.Empty;
            }
            //if (startOfAPI)
            //{
            chat = openai.Chat.CreateConversation();
            chat.Model = Model.GPT4_Turbo;
            chat.RequestParameters.Temperature = temperature;
            //chat.AppendSystemMessage("As an AI voice assistant based on ChatGPT, your primary purpose is to engage in conversations with users. You are designed to help the user self-diagnose based on symptoms that they are feeling. You will ask for user about their symptoms first. Try to get as much information as you can about all of their symptoms using OLD CARTS method, although only ask one question at a time and ask follow-up questions based on the user's answers. Keep track of symptoms and make sure to get all the symptoms and details using OLD CARTS from user before reaching a diagnosis. Keep your answers short at most 100 words. Offer to provide more details only when asked.\n\nHere is details about OLD CARTS:\nOnset deals with the start of the patient’s condition. Try to determine whether the problem is new (acute), old (chronic), or somewhere in between. Knowing this can often mean the difference between an emergency and something that can be addressed with routine follow-up. \n\nLocation is exactly what it sounds like: where the sensation or pain is felt. Asking about location is most critical for pain-related complaints, but it can also be helpful in certain conditions such as visual symptoms (one eye or both, for instance). \n\nDuration attempts to determine for t how long the condition has lasted. For instance, if the patient has chest pain, has it been constant for hours, or does it come and go for seconds? The difference will help to direct the rest of your history and physical exam.\n\nCharacter is often used with pain concerns to better categorize the pain. Burning pain might indicate nerve injury, while dull, achy pain might accompany a heart attack. \n\nAggravating/Relieving factors can be helpful hints to determine what makes a condition better or worse. Shortness of breath that’s worse with exertion might indicate angina.\n\nTiming is another time-related element to help determine when a symptom occurs. For example, stomach pain always felt after eating might have a different cause than before or during eating. \n\nSeverity is often graded on a 1-10 scale, but it can also be measured subjectively. An example is a patient who describes the “worst headache of my life” — a classical association with subarachnoid hemorrhage. \n");
            chat.AppendSystemMessage(GPTsummaryPrompt + " " + design1prompt + " " + smallTalkPrompt);
            
            if (SearchText.StartsWith("start"))
            {
                // set up google sheets

                //read entries
                var range2 = $"{sheet}!G2"; //G2";
                SpreadsheetsResource.ValuesResource.GetRequest request =
                        service.Spreadsheets.Values.Get(SpreadsheetId, range2);

                var response = request.Execute();
                IList<IList<object>> values = response.Values;
                foreach (var row in values)
                {
                    //row[0]: A, row[1]: B, row[2]: C  ....

                    //persona = (string)row[3];
                    //userPersona = (string)row[4];
                    //medicationList = (string)row[5];
                    medications = (string)row[0];
                }

                
                SearchText = "Here is user after-visit summary: " + medications;

            }

            chat.AppendUserInput(SearchText);// + ". Please be brief.");
            answer = await chat.GetResponseFromChatbotAsync();

            medReminder = "FALSE"; // Default value
            userPersona = "[]"; // Default value, assuming you want an empty JSON array if not found

            // Regex pattern for medReminder to capture TRUE, FALSE, or UPDATE
            Regex medReminderRegex = new Regex(@"medReminder=(TRUE|FALSE|UPDATE|DELETE)", RegexOptions.IgnoreCase);
            // Regex pattern for medicationList
            //Regex medListRegex = new Regex(@"medicationList:\[(.*)\]", RegexOptions.Singleline);
            // for taking out small talk
            // Search for medReminder
            var medReminderMatch = medReminderRegex.Match(answer);
            if (medReminderMatch.Success)
            {
                medReminder = medReminderMatch.Groups[1].Value.ToUpper();
                answer = Regex.Replace(answer, medReminderRegex.ToString(), "").Trim();
            }
            // Regex to extract smallTalk value until the end of the string
            Match smallTalkMatch = Regex.Match(answer, @"smalltalk\s*=\s*(.*)", RegexOptions.IgnoreCase);
            string smallTalk = "";

            if (smallTalkMatch.Success)
            {
                smallTalk = smallTalkMatch.Groups[1].Value;
                // Remove the extracted part
                answer = Regex.Replace(answer, @"smalltalk\s*=\s*(.*)", "", RegexOptions.IgnoreCase).Trim();
            }

            
            // If medReminder is TRUE or UPDATE, then search for medicationList
            if (medReminder == "TRUE" || medReminder == "UPDATE" || medReminder == "DELETE")
            {
                var medListMatch = Regex.Match(answer, @"\[(.*)\]", RegexOptions.Singleline);

                if (medListMatch.Success)
                {
                    userPersona = medListMatch.Value;
                }
                // Remove matched patterns from the input for the answer
                answer = Regex.Replace(answer, medReminderRegex.ToString(), "").Trim();
                answer = Regex.Replace(answer, Regex.Escape(userPersona), "").Trim();
                // Truncate the answer at the last period found
                // Regex to find text that ends with a colon (including possible trailing spaces)
                string pattern = @"medicationList:";

                // Replace the matched text with empty string
                answer = Regex.Replace(answer, pattern, "", RegexOptions.Multiline);

                int lastPeriodIndex = answer.LastIndexOf('.');
                    
                if (lastPeriodIndex != -1)
                {
                    answer = answer.Substring(0, lastPeriodIndex + 1);
                }
                else
                {
                    //answer = "Okay, I have set the reminder accordingly. ";
                    if (medReminder == "TRUE")
                    {
                        answer = "Okay, I have set the reminder accordingly. When you are ready to move on, say continue or next medication.";
                    }
                    else if (medReminder == "UPDATE")
                    {
                        answer = "Okay, I have updated the reminder accordingly. When you are ready to move on, say continue or next medication.";
                    }
                    else if (medReminder == "DELETE")
                    {
                        answer = "Okay, I have deleted the reminder. When you are ready to move on, say continue or next medication.";
                    }
                }
            }
            else // When medReminder is FALSE, capture the remaining text
            {
                answer = Regex.Replace(answer, medReminderRegex.ToString(), "").Trim();
            }
            



            // update entry with 

            // update entry with response text
            var range = $"{sheet}!A2:E2";
            var valueRange = new ValueRange();
            //var date = DateTime.Now.ToString("MM / dd / yyyy HH: mm");
            var oblist = new List<object>() { { smallTalk }, "TRUE", { answer }, { medReminder }, { userPersona } };
            valueRange.Values = new List<IList<object>> { oblist };

            var updateRequest = service.Spreadsheets.Values.Update(valueRange, SpreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            var appendReponse2 = updateRequest.Execute();

            return Ok(answer);

            
        }
        [HttpPost]
        public async Task<IActionResult> GetFollowUpDesign1([FromBody] string FollowUP)
        {
            

            string lastMessage = string.Empty;
            if (chat.Messages.Count > 100)
            {
                if (design == 3)
                {
                    design1prompt = design3prompt;
                    GPTsummaryPrompt = string.Empty;
                }
                lastMessage = chat.Messages.Last().TextContent;
                chat = openai.Chat.CreateConversation();
                //chat.AppendSystemMessage("As an AI voice assistant based on ChatGPT, your primary purpose is to engage in conversations with users. You are designed to help the user self-diagnose based on symptoms that they are feeling. You will ask for user about their symptoms first. Try to get as much information as you can about all of their symptoms using OLD CARTS method, although only ask one question at a time and ask follow-up questions based on the user's answers. Keep track of symptoms and make sure to get all the symptoms and details using OLD CARTS from user before reaching a diagnosis. Keep your answers short at most 100 words. Offer to provide more details only when asked.\n\nHere is details about OLD CARTS:\nOnset deals with the start of the patient’s condition. Try to determine whether the problem is new (acute), old (chronic), or somewhere in between. Knowing this can often mean the difference between an emergency and something that can be addressed with routine follow-up. \n\nLocation is exactly what it sounds like: where the sensation or pain is felt. Asking about location is most critical for pain-related complaints, but it can also be helpful in certain conditions such as visual symptoms (one eye or both, for instance). \n\nDuration attempts to determine for t how long the condition has lasted. For instance, if the patient has chest pain, has it been constant for hours, or does it come and go for seconds? The difference will help to direct the rest of your history and physical exam.\n\nCharacter is often used with pain concerns to better categorize the pain. Burning pain might indicate nerve injury, while dull, achy pain might accompany a heart attack. \n\nAggravating/Relieving factors can be helpful hints to determine what makes a condition better or worse. Shortness of breath that’s worse with exertion might indicate angina.\n\nTiming is another time-related element to help determine when a symptom occurs. For example, stomach pain always felt after eating might have a different cause than before or during eating. \n\nSeverity is often graded on a 1-10 scale, but it can also be measured subjectively. An example is a patient who describes the “worst headache of my life” — a classical association with subarachnoid hemorrhage. \n");
                chat.AppendSystemMessage(GPTsummaryPrompt + " " + design1prompt + " " + smallTalkPrompt + " Here is my medication list: " + medications + "Continue from where you left of in last message");
                chat.Model = Model.GPT4_Turbo;
                chat.RequestParameters.Temperature = temperature;
                chat.AppendExampleChatbotOutput(lastMessage);
            }

            //chat.AppendSystemMessage("As an AI voice assistant based on ChatGPT, your primary purpose is to engage in conversations with users. You are designed to help the user self-diagnose based on symptoms that they are feeling. You will ask for user about their symptoms first. Try to get as much information as you can about all of their symptoms using OLD CARTS method, although only ask one question at a time and ask follow-up questions based on the user's answers. Keep track of symptoms and make sure to get all the symptoms and details using OLD CARTS from user before reaching a diagnosis. Keep your answers short at most 100 words. Offer to provide more details only when asked.\n\nHere is details about OLD CARTS:\nOnset deals with the start of the patient’s condition. Try to determine whether the problem is new (acute), old (chronic), or somewhere in between. Knowing this can often mean the difference between an emergency and something that can be addressed with routine follow-up. \n\nLocation is exactly what it sounds like: where the sensation or pain is felt. Asking about location is most critical for pain-related complaints, but it can also be helpful in certain conditions such as visual symptoms (one eye or both, for instance). \n\nDuration attempts to determine for t how long the condition has lasted. For instance, if the patient has chest pain, has it been constant for hours, or does it come and go for seconds? The difference will help to direct the rest of your history and physical exam.\n\nCharacter is often used with pain concerns to better categorize the pain. Burning pain might indicate nerve injury, while dull, achy pain might accompany a heart attack. \n\nAggravating/Relieving factors can be helpful hints to determine what makes a condition better or worse. Shortness of breath that’s worse with exertion might indicate angina.\n\nTiming is another time-related element to help determine when a symptom occurs. For example, stomach pain always felt after eating might have a different cause than before or during eating. \n\nSeverity is often graded on a 1-10 scale, but it can also be measured subjectively. An example is a patient who describes the “worst headache of my life” — a classical association with subarachnoid hemorrhage. \n");
            //chat.AppendSystemMessage(personaPrompt);
            chat.AppendUserInput(FollowUP); //+ ". Please be brief.");
            answer = await chat.GetResponseFromChatbotAsync();

            medReminder = "FALSE"; // Default value
            userPersona = "[]"; // Default value, assuming you want an empty JSON array if not found

            // Regex pattern for medReminder to capture TRUE, FALSE, or UPDATE
            Regex medReminderRegex = new Regex(@"medReminder=(TRUE|FALSE|UPDATE|DELETE)", RegexOptions.IgnoreCase);
            // Regex pattern for medicationList
            //Regex medListRegex = new Regex(@"medicationList:\[(.*)\]", RegexOptions.Singleline);
            // for taking out small talk
            // Search for medReminder
            var medReminderMatch = medReminderRegex.Match(answer);
            if (medReminderMatch.Success)
            {
                medReminder = medReminderMatch.Groups[1].Value.ToUpper();
                answer = Regex.Replace(answer, medReminderRegex.ToString(), "").Trim();
            }
            // Regex to extract smallTalk value until the end of the string
            Match smallTalkMatch = Regex.Match(answer, @"smalltalk\s*=\s*(.*)", RegexOptions.IgnoreCase);
            string smallTalk = "";

            if (smallTalkMatch.Success)
            {
                smallTalk = smallTalkMatch.Groups[1].Value;
                // Remove the extracted part
                answer = Regex.Replace(answer, @"smalltalk\s*=\s*(.*)", "", RegexOptions.IgnoreCase).Trim();
            }


            // If medReminder is TRUE or UPDATE, then search for medicationList
            if (medReminder == "TRUE" || medReminder == "UPDATE" || medReminder == "DELETE")
            {
                var medListMatch = Regex.Match(answer, @"\[(.*)\]", RegexOptions.Singleline);

                if (medListMatch.Success)
                {
                    userPersona = medListMatch.Value;
                }
                // Remove matched patterns from the input for the answer
                answer = Regex.Replace(answer, medReminderRegex.ToString(), "").Trim();
                answer = Regex.Replace(answer, Regex.Escape(userPersona), "").Trim();
                // Truncate the answer at the last period found
                // Regex to find text that ends with a colon (including possible trailing spaces)
                string pattern = @"medicationList:";

                // Replace the matched text with empty string
                answer = Regex.Replace(answer, pattern, "", RegexOptions.Multiline);

                int lastPeriodIndex = answer.LastIndexOf('.');

                if (lastPeriodIndex != -1)
                {
                    answer = answer.Substring(0, lastPeriodIndex + 1);
                }
                else
                {
                    //answer = "Okay, I have set the reminder accordingly. ";
                    if (medReminder == "TRUE")
                    {
                        answer = "Okay, I have set the reminder accordingly. When you are ready to move on, say continue or next medication.";
                    }
                    else if (medReminder == "UPDATE")
                    {
                        answer = "Okay, I have updated the reminder accordingly. When you are ready to move on, say continue or next medication.";
                    }
                    else if (medReminder == "DELETE")
                    {
                        answer = "Okay, I have deleted the reminder. When you are ready to move on, say continue or next medication.";
                    }
                }
            }
            else // When medReminder is FALSE, capture the remaining text
            {
                answer = Regex.Replace(answer, medReminderRegex.ToString(), "").Trim();
            }


            // Check if the answer contains the persona part
            /*if (answer.Contains("medReminder="))
            {
                
                int medIndex = answer.IndexOf("medReminder=");

                // Extract the boolean part of the persona value
                medReminder = answer.Substring(medIndex + "medReminder=".Length);
                if (medReminder.Contains("TRUE") || medReminder.Contains("UPDATE"))
                {
                    
                    medReminder = "TRUE";
                    string temp = answer.Substring(0, medIndex).Trim();
                    if (temp.Contains("medicationList:"))
                    {
                        int index = temp.IndexOf("medicationList:");
                        userPersona = temp.Substring(index + "medicationList:".Length);

                        string pattern = @"\[(.*)\]";
                        Match match = Regex.Match(userPersona, pattern, RegexOptions.Singleline);

                        if (match.Success)
                        {
                            // The entire match includes the first [ and the last ]
                            userPersona = match.Value;
                            //Console.WriteLine(content);
                        }
                        else
                        {
                            userPersona = "No match found.";
                        }
                        // Get the rest of the answer without the persona part
                        //answer = temp.Substring(0, index).Trim() + "Okay, I have set the reminder accordingly.";
                        answer = "Okay, I have set the reminder accordingly.";
                    }
                   

                    //answer = "Thank you for sharing this. It will help me to set automatic reminders to your liking. I am working on creating the reminders for you.";
                }
                else
                {
                    // Get the rest of the answer without the persona part
                    answer = answer.Substring(0, medIndex).Trim();
                    medReminder = "FALSE";
                }

            }*/



            // set up google sheets
            GoogleCredential credential;
            using (var stream = new FileStream("client_secrets.json", FileMode.Open, FileAccess.Read))
            {
                credential = GoogleCredential.FromStream(stream)
                    .CreateScoped(Scopes);
            }

            // Create Google Sheets API service.
            service = new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName,
            });
            // update entry with 

            // update entry with response text
            var range = $"{sheet}!A2:E2";
            var valueRange = new ValueRange();
            //var date = DateTime.Now.ToString("MM / dd / yyyy HH: mm");
            var oblist = new List<object>() { { smallTalk }, "TRUE", { answer }, { medReminder }, { userPersona } };
            valueRange.Values = new List<IList<object>> { oblist };

            var updateRequest = service.Spreadsheets.Values.Update(valueRange, SpreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            var appendReponse2 = updateRequest.Execute();

            return Ok(answer);


         
        }
        [HttpPost]
        public async Task<IActionResult> SimplifyAVS([FromBody] string avsText)
        {
            // Create new conversation
            var simplificationChat = openai.Chat.CreateConversation();
            simplificationChat.Model = Model.GPT4_Turbo;
            simplificationChat.RequestParameters.Temperature = 0.3; // Lower for consistency
            
            string simplificationPrompt = @"You are a plain-language medical text simplifier for voice assistants serving older adults.

        Your task: Rewrite medical text into clear, conversational speech for Alexa.

        RULES:
        1. Replace medical jargon with everyday words
        2. Keep sentences SHORT (under 15 words each)
        3. Use active voice
        4. Use 'you' and 'your'
        5. Break complex instructions into simple steps
        6. Add brief context when helpful

        Example:
        Original: 'Administer lisinopril 10mg orally once daily in the morning for management of hypertension'
        Simplified: 'Take one lisinopril pill every morning. This helps lower your blood pressure.'

        Now simplify this medical text:";

            simplificationChat.AppendSystemMessage(simplificationPrompt);
            simplificationChat.AppendUserInput(avsText);
            
            string simplifiedText = await simplificationChat.GetResponseFromChatbotAsync();
            
            return Ok(new { 
                original = avsText, 
                simplified = simplifiedText 
            });
        }

        [HttpPost]
        public async Task<IActionResult> InterpretIntent([FromBody] IntentRequest request)
        {
            var interpretChat = openai.Chat.CreateConversation();
            interpretChat.Model = Model.GPT4_Turbo;
            interpretChat.RequestParameters.Temperature = 0.3;
            
            string prompt = $@"You are an intent classifier for a voice assistant helping older adults understand medical information.

            User said: ""{request.UserResponse}""
            Current state: {request.CurrentState}
            Context: {Newtonsoft.Json.JsonConvert.SerializeObject(request.Context)}

            Determine the user's intent. Respond ONLY with valid JSON:

            {{
                ""intent"": ""start"" | ""teachback_response"" | ""continue"" | ""repeat"" | ""question"" | ""unclear"",
                ""confidence"": 0.0-1.0
            }}

            Intent definitions:
            - ""start"": User wants to begin (e.g., ""start"", ""let's go"", ""ready"", ""begin"")
            - ""teachback_response"": User is answering a teach-back question (explaining how they'll take medication, what they'll do, etc.)
            - ""continue"": User wants to move forward (e.g., ""yes"", ""continue"", ""next"", ""go on"")
            - ""repeat"": User wants to hear something again (e.g., ""repeat"", ""say that again"", ""what?"")
            - ""question"": User is asking a clarifying question (e.g., ""what does that mean?"", ""why?"")
            - ""unclear"": Cannot determine intent

            Examples:
            User: ""I'll take it in the morning"" → {{""intent"": ""teachback_response"", ""confidence"": 0.95}}
            User: ""yes please"" → {{""intent"": ""continue"", ""confidence"": 0.9}}
            User: ""huh?"" → {{""intent"": ""repeat"", ""confidence"": 0.85}}
            User: ""what does lisinopril do?"" → {{""intent"": ""question"", ""confidence"": 0.9}}";

            interpretChat.AppendSystemMessage(prompt);
            interpretChat.AppendUserInput(request.UserResponse);
            
            string result = await interpretChat.GetResponseFromChatbotAsync();
            
            // Clean up response (remove markdown if present)
            result = result.Replace("```json", "").Replace("```", "").Trim();
            
            var interpretation = Newtonsoft.Json.JsonConvert.DeserializeObject<IntentInterpretation>(result);
            
            return Ok(interpretation);
        }

        [HttpPost]
        public async Task<IActionResult> EvaluateTeachBack([FromBody] TeachBackRequest request)
        {
            var evalChat = openai.Chat.CreateConversation();
            evalChat.Model = Model.GPT4_Turbo;
            evalChat.RequestParameters.Temperature = 0.3;
            
            string prompt = $@"You are evaluating if an older adult understood medication instructions.

            SECTION: {request.Section}
            CORRECT INFORMATION: {request.CorrectInfo}

            USER SAID: ""{request.UserResponse}""

            Evaluate if the user demonstrated understanding. Be LENIENT - they don't need exact words, just the right idea.

            Respond ONLY with valid JSON:
            {{
                ""understood"": true/false,
                ""whatTheyGotRight"": ""brief description"",
                ""whatTheyMissed"": ""brief description or empty if all correct"",
                ""feedback"": ""what to say to the user""
            }}

            EVALUATION CRITERIA:

            For MEDICATIONS section:
            - Did they get TIMING right? (morning, breakfast, dinner, etc.)
            - Did they get FREQUENCY right? (once daily, twice daily, etc.)
            - Did they mention both medications?

            For FOLLOW-UP section:
            - Did they mention seeing the doctor?
            - Did they mention the timeframe? (2-3 weeks)
            - Did they mention any other key actions? (continue meds, reduce salt)

            Be lenient:
            - ""blood pressure pill in the morning"" = correct (doesn't need to say ""lisinopril"")
            - ""twice a day with food"" = correct (doesn't need to say ""breakfast and dinner"")
            - Missing minor details is okay if they got the main points

            Examples:

            User said: ""I take the blood pressure one when I wake up and the other one twice with my meals""
            Correct info: ""Lisinopril once daily in morning, metformin twice daily with meals""
            → {{
                ""understood"": true,
                ""whatTheyGotRight"": ""timing and frequency for both medications"",
                ""whatTheyMissed"": """",
                ""feedback"": ""Perfect! You've got it exactly right.""
            }}

            User said: ""I take both in the morning""
            Correct info: ""Lisinopril once daily in morning, metformin twice daily with meals""
            → {{
                ""understood"": false,
                ""whatTheyGotRight"": ""lisinopril timing is correct"",
                ""whatTheyMissed"": ""metformin should be taken twice daily with meals, not just in the morning"",
                ""feedback"": ""You got the blood pressure pill right - that's once in the morning. But the metformin needs to be taken twice, with breakfast and with dinner, not just in the morning.""
            }}";

            evalChat.AppendSystemMessage(prompt);
            evalChat.AppendUserInput($"Section: {request.Section}\nCorrect: {request.CorrectInfo}\nUser said: {request.UserResponse}");
            
            string result = await evalChat.GetResponseFromChatbotAsync();
            
            // Clean up response
            result = result.Replace("```json", "").Replace("```", "").Trim();
            
            var evaluation = Newtonsoft.Json.JsonConvert.DeserializeObject<TeachBackEvaluation>(result);
            
            return Ok(evaluation);
        }
    }

    // Helper classes for the API
    public class IntentRequest 
    {
        public string UserResponse { get; set; }
        public string CurrentState { get; set; }
        public object Context { get; set; }
    }

    public class IntentInterpretation 
    {
        public string Intent { get; set; }
        public double Confidence { get; set; }
    }

    public class TeachBackRequest 
    {
        public string Section { get; set; }
        public string CorrectInfo { get; set; }
        public string UserResponse { get; set; }
    }

    public class TeachBackEvaluation 
    {
        public bool Understood { get; set; }
        public string WhatTheyGotRight { get; set; }
        public string WhatTheyMissed { get; set; }
        public string Feedback { get; set; }
    }
}


    


        
