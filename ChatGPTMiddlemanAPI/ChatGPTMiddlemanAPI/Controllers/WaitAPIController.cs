using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4.Data;
using Google.Apis.Sheets.v4;
using Microsoft.AspNetCore.Mvc;

namespace ChatGPTMiddlemanAPI.Controllers
{
    [Route("api/[controller]/[action]")]
    [ApiController]
    public class WaitAPIController : ControllerBase
    {
        static readonly string[] Scopes = { SheetsService.Scope.Spreadsheets };
        static readonly string ApplicationName = "Current Legislators";
        static readonly string SpreadsheetId = "1BdAKUx_KYgbJMtvCYHEDKEeXCdsAyYBHmlNUiObO-_s";
        static readonly string sheet = "ChatGPT-database";
        static SheetsService? service;
        //static DateTime startDate = DateTime.Now;
        static int design = 3;
        static bool followUps = false;
        static string persona = "FALSE";
        static string summaryGPT = string.Empty;
        static string medicationList = string.Empty;
        static string smallTalk = string.Empty;
        public void ClearSpreadSheet()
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
            // update entry with FALSE
            var range2 = $"{sheet}!B2:C2";
            var valueRange = new ValueRange();
            //var date = DateTime.Now.ToString("MM / dd / yyyy HH: mm");
            var oblist = new List<object>() { "FALSE", "" };

            valueRange.Values = new List<IList<object>> { oblist };

            var updateRequest = service.Spreadsheets.Values.Update(valueRange, SpreadsheetId, range2);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            var appendReponse2 = updateRequest.Execute();




        }

        [HttpPost]
        public async Task<IActionResult> CallChatGPT([FromBody] string SearchText, bool followUP , bool tryAgain = false)
        {
            string responseText = "";
            if (!tryAgain)
            {
                var httpClient = new HttpClient();
                var url = "";
                //TimeSpan elapsed = DateTime.Now - startDate;
                //startDate = DateTime.Now;
                //querries++;
                ClearSpreadSheet();
                if (followUps) //|| elapsed.Minutes <= 20)// && querries <=10))
                {
                    if (design == 2)
                    {
                        url = "https://chatgptwebapiv1-h5bfgje7hkand4dp.canadacentral-01.azurewebsites.net/api/ChatGpt/GetFollowUp";
                    }
                    
                    else
                    {
                        url = "https://chatgptwebapiv1-h5bfgje7hkand4dp.canadacentral-01.azurewebsites.net/api/ChatGpt/GetFollowUpDesign1";

                    }
                }
                else
                {
                    if (design == 2)
                    {
                        url = "https://chatgptwebapiv1-h5bfgje7hkand4dp.canadacentral-01.azurewebsites.net/api/ChatGpt/GetOpenAIResponse";
                    }

                    else
                    {
                        url = "https://chatgptwebapiv1-h5bfgje7hkand4dp.canadacentral-01.azurewebsites.net/api/ChatGpt/GetOpenAIResponseDesign1";

                    }
                    
                    followUps = true;
                    //querries = 0;
                }
                var requestBody = "\"" + SearchText + "\"";
                var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
                httpRequest.Headers.Accept.Clear();
                httpRequest.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("*/*"));
                httpRequest.Content = new StringContent(requestBody, System.Text.Encoding.UTF8, "application/json");
                try
                {
                    // Send the request and get the response
                    //var responseGPT =  httpClient.Send(httpRequest);
                    httpClient.SendAsync(httpRequest);
                    // Ensure a successful response
                    //responseGPT.EnsureSuccessStatusCode();

                    // Read the response content
                    //var responseBody = await responseGPT.Content.ReadAsStringAsync();

                    // Process the response data as needed
                    //Console.WriteLine("Response: " + responseBody);
                    //responseText = responseBody;
                }
                catch (HttpRequestException ex)
                {
                    Console.WriteLine("Error: " + ex.Message);
                }
                /*finally
                {
                    // Dispose of the HttpClient instance when done
                    httpClient.Dispose();
                }*/
            }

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


            //System.Threading.Thread.Sleep(1000);


            //read enteriesss

            var range = $"{sheet}!A2:E2";
            SpreadsheetsResource.ValuesResource.GetRequest request =
                    service.Spreadsheets.Values.Get(SpreadsheetId, range);

            var response = request.Execute();
            IList<IList<object>> values = response.Values;
            if (values != null && values.Count > 0)
            {
                foreach (var row in values)
                {
                    // Print columns A to F, which correspond to indices 0 and 4.
                    //Console.WriteLine("{0} | {1} ", row[0], row[1], row[2]);
                    var indicator = "" + (row[1]);
                    persona = (string)row[3];
                    smallTalk = (string)row[0];
                    //medicationList = (string)row[4]; //userpersona is google sheet contains medicationlist in design2
                    /// If persona is TRUE Let's create the reminder.... 
                    /// 
                    if (persona == "TRUE" && design == 2)
                    {
                        var httpClient = new HttpClient();
                        var url = "https://chatgptwebapiv1-h5bfgje7hkand4dp.canadacentral-01.azurewebsites.net/api/ChatGpt/GetMedicationList";
                        
                        var requestBody = "\"" + SearchText + "\"";
                        var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
                        httpRequest.Headers.Accept.Clear();
                        httpRequest.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("*/*"));
                        httpRequest.Content = new StringContent(requestBody, System.Text.Encoding.UTF8, "application/json");
                        try
                        {
                            // Send the request and get the response
                            //var responseGPT =  httpClient.Send(httpRequest);
                            httpClient.SendAsync(httpRequest);
                            // Ensure a successful response
                            //responseGPT.EnsureSuccessStatusCode();

                            // Read the response content
                            //var responseBody = await responseGPT.Content.ReadAsStringAsync();

                            // Process the response data as needed
                            //Console.WriteLine("Response: " + responseBody);
                            //responseText = responseBody;
                        }
                        catch (HttpRequestException ex)
                        {
                            Console.WriteLine("Error: " + ex.Message);
                        }
                    }

                    if (indicator == "FALSE" || indicator == "")
                    {
                        //string emptyString = string.Empty;
                        var answer = new Dictionary<string, string>
                        {
                            { "GPTresponse",  "Still working on that"},
                            { "persona", persona },
                            { "smallTalk", smallTalk }
                        };
                        return Ok(answer);
                    }
                    else if (indicator == "TRUE")
                    {
                        responseText = (string)row[2] + ' ';

                        smallTalk = (string)row[0];
                        var range2 = $"{sheet}!B2:D2";
                        var valueRange = new ValueRange();
                        //var date = DateTime.Now.ToString("MM / dd / yyyy HH: mm");
                        var oblist = new List<object>() { "FALSE", "", "FALSE" }; //DID NOT TEST DESIGN2 WITH PERSONA SET AS FALSE HERE
                        if (design == 2)
                        {
                            range2 = $"{sheet}!B2:C2";
                            valueRange = new ValueRange();
                            //var date = DateTime.Now.ToString("MM / dd / yyyy HH: mm");
                            oblist = new List<object>() { "FALSE", "" };
                        }
                        valueRange.Values = new List<IList<object>> { oblist };

                        var updateRequest = service.Spreadsheets.Values.Update(valueRange, SpreadsheetId, range2);
                        updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
                        var appendReponse2 = updateRequest.Execute();

                        var answer = new Dictionary<string, string>
                        {
                            { "GPTresponse", responseText },
                            { "persona", persona },
                            { "smallTalk", smallTalk }
                    };

                        return Ok(answer);
                    }

                }
            }
            else
            {
                Console.WriteLine("No data found.");
            }


            // create entry

            /*range = $"{sheet}!A:C";
            var valueRange = new ValueRange();

            var oblist = new List<object>() { "20!", "FALSE", "no response yet" };
            valueRange.Values = new List<IList<object>> { oblist };

            var appendRequest = service.Spreadsheets.Values.Append(valueRange, SpreadsheetId, range);
            appendRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.USERENTERED;
            var appendReponse = appendRequest.Execute();*/




            return Ok(responseText);
        }



        [HttpPost]
        public async Task<IActionResult> GetInforFromSheets([FromBody] string getInfo) // SearchText is what the Alexa skills want from sheets
        {

            string continueConvo = "FALSE";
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


            //System.Threading.Thread.Sleep(1000);


            //read enteriesss
            //string summaryGPT = string.Empty;
            var range = $"{sheet}!A2:I2";
            SpreadsheetsResource.ValuesResource.GetRequest request =
                    service.Spreadsheets.Values.Get(SpreadsheetId, range);

            var response = request.Execute();
            IList<IList<object>> values = response.Values;
            if (values != null && values.Count > 0)
            {
                foreach (var row in values)
                {
                    // Print columns A to F, which correspond to indices 0 and 4.
                    //Console.WriteLine("{0} | {1} ", row[0], row[1], row[2]);
                    persona = (string)row[3];
                    summaryGPT = (string)row[7];// + "patientInfo:" + (string)row[8];

                    if (design == 2)
                    {
                        medicationList = (string)row[5];
                    }
                    else
                    {
                        medicationList = (string)row[4];
                    }
                    
                    
                    if (followUps)
                    {
                        continueConvo = "TRUE";
                    }
                    var answer = new Dictionary<string, string>
                    {
                        { "summaryGPT", summaryGPT },
                        { "persona", persona },
                        { "medicationList", medicationList },
                        { "continueConvo", continueConvo }
                    };

                    //responseText = "Hello I am sending data";
                    return Ok(answer);
            

                }
            }
            else
            {
                Console.WriteLine("No data found.");
            }


            var answer2 = new Dictionary<string, string>
            {
                { "summaryGPT", summaryGPT },
                { "persona", persona },
                { "medicationList", medicationList },
                { "continueConvo", continueConvo }
            };




            return Ok(answer2);
        }
    }

}
