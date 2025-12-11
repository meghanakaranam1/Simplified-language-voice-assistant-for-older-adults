/* *
 * This sample demonstrates handling intents from an Alexa skill using the Alexa Skills Kit SDK (v2).
 * Please visit https://alexa.design/cookbook for additional examples on implementing slots, dialog management,
 * session persistence, api calls, and more.
 * */
const Alexa = require('ask-sdk-core');
const AWS = require("aws-sdk");
const ddbAdapter = require('ask-sdk-dynamodb-persistence-adapter');

const axios = require('axios');
const https = require('https');
var followUp = "false";
var tryAgain = "false";
const timeOut = 6000;
const sayIt = 2000;
//const task = "medical"; 
//const task = "trip"; 
const task = "discuss";

const apiCall = {call primary middlemanAPI} ; TODO
var questionAsked = false;

// Health Summary API Configuration
const API_URL = 'chatgptwebapiv1-h5bfgje7hkand4dp.canadacentral-01.azurewebsites.net';

// Sample AVS texts - these should eventually come from an API or database
const AVS_SAMPLES = [
    "Administer lisinopril 10mg orally once daily in the morning for management of hypertension. Take metformin 500mg twice daily with meals for glycemic control.",
    "Schedule appointment with cardiology within 2-3 weeks for echocardiogram evaluation. Continue current pharmacological regimen. Maintain sodium restriction of less than 2000mg daily.",
    "Apply antibiotic ointment to surgical incision site twice daily. Monitor for signs of infection including erythema, warmth, or purulent drainage. Keep incision dry for 10-14 days post-operatively."
];

// Function to call SimplifyAVS API
function callSimplifyAPI(text) {
    return new Promise((resolve, reject) => {
        const postData = JSON.stringify(text);
        
        const options = {
            hostname: API_URL,
            path: '/api/ChatGpt/SimplifyAVS',
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'Content-Length': Buffer.byteLength(postData)
            }
        };
        
        const req = https.request(options, (res) => {
            let data = '';
            
            res.on('data', (chunk) => {
                data += chunk;
            });
            
            res.on('end', () => {
                try {
                    resolve(JSON.parse(data));
                } catch (e) {
                    reject(e);
                }
            });
        });
        
        req.on('error', (e) => {
            reject(e);
        });
        
        req.write(postData);
        req.end();
    });
}

// Simple teach-back evaluation (can be enhanced with API call later)
function evaluateTeachBack(userResponse, correctInfo, sectionType, correctionCount) {
    const userLower = userResponse.toLowerCase();
    const correctLower = correctInfo.toLowerCase();
    
    // For medications section
    if (sectionType === 'medications') {
        const hasLisinopril = userLower.includes('lisinopril') || userLower.includes('blood pressure') || (userLower.includes('morning') && !userLower.includes('metformin'));
        const hasMetformin = userLower.includes('metformin') || (userLower.includes('twice') && !userLower.includes('lisinopril'));
        const hasMorning = userLower.includes('morning');
        const hasTwice = userLower.includes('twice') || userLower.includes('two times') || userLower.includes('2 times') || userLower.includes('breakfast') && userLower.includes('dinner');
        
        // Check for "I don't know" or similar
        if (userLower.includes("don't know") || userLower.includes("dont know") || userLower.includes("i don't") || userLower === "i don't know") {
            if (correctionCount === 0) {
                return { understood: false, feedback: "That's okay, let me help clarify. You have two medicines to take. Can you tell me one more time how you'll take these medicines?" };
            } else {
                return { understood: false, feedback: "That's completely okay! Let me help you remember. You take lisinopril once in the morning, and metformin with breakfast and dinner. Want to hear the next part?" };
            }
        }
        
        // Check for "just once a day" or similar incomplete responses
        if ((userLower.includes('once') || userLower.includes('one time')) && !hasTwice && !hasMetformin) {
            return { understood: false, feedback: "That's completely okay! Let me help you remember. You take lisinopril once in the morning, and metformin with breakfast and dinner. Want to hear the next part?" };
        }
        
        // Perfect response
        if (hasLisinopril && hasMetformin && hasMorning && hasTwice) {
            return { understood: true, feedback: "Great job! You've got the timing right for both medications. Want to hear the next part?" };
        } 
        // Partial: got metformin but missed lisinopril (first correction)
        else if (hasMetformin && hasTwice && !hasLisinopril && correctionCount === 0) {
            return { understood: false, feedback: "Good! You remembered metformin twice a day. Don't forget about lisinopril in the morning too. Can you tell me one more time how you'll take these medicines?" };
        } 
        // After second correction or incomplete response
        else {
            if (correctionCount >= 1) {
                return { understood: false, feedback: "That's completely okay! Let me help you remember. You take lisinopril once in the morning, and metformin with breakfast and dinner. Want to hear the next part?" };
            } else {
                return { understood: false, feedback: "Let me help clarify. You have two medicines to take. Can you tell me one more time how you'll take these medicines?" };
            }
        }
    }
    
    // For follow-up section
    if (sectionType === 'followup') {
        const hasDoctor = userLower.includes('doctor') || userLower.includes('appointment') || userLower.includes('call') || userLower.includes('heart');
        const hasTimeframe = userLower.includes('2') || userLower.includes('two') || userLower.includes('week') || userLower.includes('weeks');
        const hasSalt = userLower.includes('salt') || userLower.includes('sodium');
        
        if (hasDoctor && hasTimeframe && hasSalt) {
            return { understood: true, feedback: "Perfect! You've got the key steps. Would you like to continue to the next section, or go over anything again?" };
        } else {
            return { understood: false, feedback: "Let me help clarify. You need to make an appointment with the heart doctor in 2 to 3 weeks, and eat less salt. Can you tell me what you'll do next?" };
        }
    }
    
    return { understood: true, feedback: "Great!" };
}




//var index_ques = 20;
const index_max = 14;
var fillers = [];
var filler_questions = [];
const intro_hi = ["Hello! ", "Hi! ", "Hey! ", "Welcome! "]
const intro_agent =["I am an intelligent conversational assistant designed to present requested information. ", 
"I am an intelligent virtual agent programmed to provide you with the requested information to the best of my ability. ",
"I am an AI assistant intended to furnish relevant information on request. ",
"As an intelligent voice assistant my purpose is to provide requested information as accurately as possible. ",
"I am here to provide information. "];
const intro = ['How can I assist you today?', 'What do you wanna know?', 'What questions do you have?', 'What would you like to know?'  ];
const other = ['Any other questions for me?', 'What else can I help you with?', 'Anything else you\'d like to know?', 'Anything else?'];
const bye = ["Goodbye!", "Untill next time!", "Take care!", "Stay safe!", "Bye!", "Have a good one!"];
var meanwhile = [];
const acknowledge = ["Hmm... ", "Well... ", "Noted... ", "Thanks for sharing... ", " I see... ", "Alright... "];
const LaunchRequestHandler = {
    canHandle(handlerInput) {
        const requestType = Alexa.getRequestType(handlerInput.requestEnvelope);
        if (requestType !== 'LaunchRequest') {
            return false;
        }
        
        // Check if this is a health summary launch
        const request = handlerInput.requestEnvelope.request;
        if (request && request.intent && request.intent.name === 'HealthSummaryIntent') {
            return false; // Let HealthSummaryLaunchHandler handle it
        }
        
        return true;
    },
     handle(handlerInput) {
        const index = Math.floor(Math.random() * 3);
        const index_hi = Math.floor(Math.random() * 3);
        const index_agent = Math.floor(Math.random() * 4); 
        const index2 = Math.floor(Math.random() * 3);
        let speakOutput = "" ;
        const reprompting = intro[index2];
        tryAgain = "false";
        
        if (task ==="medical"){
            speakOutput = "Oh! seems like you are not feeling well! May be I can help figure out what's wrong?";
            meanwhile = ["In the meantime... ","I am looking it up, meanwhile... ","While I get that for you... ","As I get that for you... ","While I am fetching that... ", "While we wait... "];
            fillers = ["Let me check that!", "searching!", "looking it up!", "fetching that!", "I'll quickly look that up!", "let me check!", "I'm on it!", "Give me a sec!", "Hold tight, looking!"];
            filler_questions = ["What's been the highlight of your week so far?", "Do you enjoy going outside?", "Are you a morning person or a night owl?", "Did you do anything new today?", "What's your typical day like?", 
            "What is your favorite food?", "What's your favorite hobby or pastime?", "Do you enjoy outdoor activities like hiking, biking, or camping?" ,"Do you have any pets?", "Have you seen any good movies or TV shows lately?", 
            "Any specific plans for today?", "What's a good book that you have read?", "What's your favourite way to relax?", "Are you watching any shows recently?", "Have you eaten at a good restaurant recently?"];
        }
        else if (task === "trip" || task ==="lab"){
            speakOutput = intro_hi[index_hi] + intro_agent[index_agent]  + intro[index];
            meanwhile = ["In the meantime... ","I am looking it up, meanwhile... ","While I get that for you... ","As I get that for you... ","While I am fetching that... ", "While we wait... "];
            fillers = ["Let me check that!", "searching!", "looking it up!", "fetching that!", "I'll quickly look that up!", "let me check!", "I'm on it!", "Give me a sec!", "Hold tight, looking!"];
            filler_questions = ["How are you today?", "How's your day going?", "Have you tried any new activities recently?", "Do you follow any sports or sporting events?",  "Do you like to keep to yourself?", 
            "How has the world changed since you were growing up?", "What are your plans for the day?", "Any interesting plans for next weekend?", "Do you have a favorite dessert?", "Do you know how to cook?", 
            "What kind of music do you like?",  "Are there any skills you've been meaning to learn or improve?", "Are you a fan of any particular TV show or movie genre?", "How do you like to celebrate special occasions or milestones?", "Do you have any favorite travel destinations or dream places to visit?"];
        }
        else if (task ==="discuss"){
            speakOutput = intro_hi[index_hi] + "I am a voice assistant designed to engage in a discussion with you. What would you like to talk about?" ;
            meanwhile = ["In the meantime... ","Thinking, meanwhile... ","While I think it over... ","As I contemplate that... ","While I am thinking about that... ", "While I ponder over that... "];
            fillers = ["Let me think about that!", "Hmmm. thinking!", "Just a moment!", "Hold on! contemplating.", "I'm going to give this some thought.", "Let me ponder that for a bit!", "Hmm, thinking it through!", "Processing my thoughts!", "Need a moment"];
            filler_questions = ["Do you listen to recent news?", "What recent news surprised you?", "How do you stay informed about political issues and events?", "Where would you rather live, Texas or Maryland?", "Who do you think will win the next US election? Republicans or Democrats?",
            "What do you do?", "What is your field?", "What's your favorite subject in school or college?",  "What advice would you give to someone starting their first year of college?", "What do you do for fun?", 
            "Do you live in a big city?", "What's your favorite spot to study or work? ", "What's your go-to method for staying focused while working?","Do you use any online learning platforms?" , "What's your favorite memory from your time at school or college so far?" ]
          
        }
        
        return handlerInput.responseBuilder
            .speak(speakOutput)
            .reprompt(reprompting)
            .getResponse();
    }
};



const AskChatGPTIntentHandler = {
  canHandle(handlerInput) {
    return Alexa.getRequestType(handlerInput.requestEnvelope) === 'IntentRequest'
      && (Alexa.getIntentName(handlerInput.requestEnvelope) === 'AskChatGPTIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhatIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhoIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhereIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhenIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhyIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhichIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhoseIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'HowIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'DoIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'HaveIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'CouldIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'AreIntent'
      || Alexa.getIntentName(handlerInput.requestEnvelope) === 'TellIntent');
  },
  async handle(handlerInput) {
    let startTime = Date.now();
    var question = 
            Alexa.getSlotValue(handlerInput.requestEnvelope, 'question');
    if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhatIntent'){
        question = "What " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'HowIntent'){
        question = "How " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhoIntent'){
        question = "Who " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhereIntent'){
        question = "Where " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhenIntent'){
        question = "When " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhichIntent'){
        question = "Which " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhoseIntent'){
        question = "Whose " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'WhyIntent'){
        question = "Why " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'DoIntent'){
        question = "Do " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'HaveIntent'){
        question = "Have " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'CouldIntent'){
        question = "Should " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'AreIntent'){
        question = "Are " + question;
    }
    else if (Alexa.getIntentName(handlerInput.requestEnvelope) === 'TellIntent'){
        question = "Tell " + question;
    }
    
    const timeoutId = setTimeout(() => {
    
        let progressiveApiResponsePromise = axios.post('https://api.amazonalexa.com/v1/directives', request, {
          headers: {
            Authorization: `Bearer ${apiAccessToken}`,
            'Content-Type': 'application/json'
          }
        })
        .then(response => {
          console.log('Directive sent successfully!');
        })
        .catch(error => {
          console.error('Error sending directive:', error);
        });
    
   //flagProgressiveAPI = true;
    
   
    },sayIt);
    
    
    //////////
    
    let apiUrl = apiCall+followUp+'&tryAgain='+tryAgain;

    let apiResponsePromise = axios.post(apiUrl, "\"" + question + "\"", {
      headers: {
        //Authorization: authToken,
        'Content-Type': 'application/json',
        accept: '*/*',
      },
    });
    

    //progressive call 
   
   // Get the API access token and request ID
    const apiAccessToken = handlerInput.requestEnvelope.context.System.apiAccessToken;
    const requestId = handlerInput.requestEnvelope.request.requestId;

   
    const index_filler = Math.floor(Math.random() * 8);
    const repromptText2 = fillers[index_filler];
    
   
   const directive = {
      type: 'VoicePlayer.Speak',
      speech: repromptText2, 
    };
    const request = {
      header: {
        requestId: requestId
      },
      directive: directive
    };
    /////////////////////////////////////
    
    var speakOutput = await apiResponsePromise;
    let currentTime = Date.now();
    while (speakOutput.data === "Still working on that" && currentTime-startTime < timeOut){
        //counter++;
        tryAgain = "true";
        const apiUrl =apiCall+followUp+'&tryAgain='+tryAgain;
        let apiResponsePromise = axios.post(apiUrl,  "\"trying again\"", {
          headers: {
            //Authorization: authToken,
            'Content-Type': 'application/json',
            accept: '*/*',
          },
    });
    speakOutput = await apiResponsePromise;
    currentTime = Date.now();

    }
    clearTimeout(timeoutId);
    if (followUp === "false"){
        followUp = "true";
    }
    var repromptText = "";
    if (speakOutput.data === "Still working on that"){
        tryAgain = "true";
        repromptText = "Should I continue?";
        const index_meanwhile = Math.floor(Math.random() * 6);
        const attributesManager = handlerInput.attributesManager;
        let attributes = await attributesManager.getPersistentAttributes() || {};
        var counter = attributes.hasOwnProperty('counter')? attributes.counter : 0;
        speakOutput.data = meanwhile[index_meanwhile] + filler_questions[counter];
        if (counter >= index_max)
        {
            counter = -1;
        }
        counter++;
        attributes = {"counter":counter};
        
        attributesManager.setPersistentAttributes(attributes);
        await attributesManager.savePersistentAttributes();
        
        questionAsked = true;
        

    }
    else{
        if (questionAsked)
        {
            const index4 = Math.floor(Math.random() * 5);
            speakOutput.data =  acknowledge[index4] + speakOutput.data;
            questionAsked = false;
        }
        tryAgain = "false";
        const index2 = Math.floor(Math.random() * 3);
        repromptText = other[index2];
    }
    
   
    

    return handlerInput.responseBuilder
      .speak(speakOutput.data) 
      .reprompt(repromptText)
      .getResponse();
      
  }
};

const TryAgainIntentHandler = {
    canHandle(handlerInput) {
        return Alexa.getRequestType(handlerInput.requestEnvelope) === 'IntentRequest'
            && (Alexa.getIntentName(handlerInput.requestEnvelope) === 'AMAZON.ResumeIntent'
            || Alexa.getIntentName(handlerInput.requestEnvelope) === 'AMAZON.YesIntent');
    },
    async handle(handlerInput) {
        let startTime = Date.now();
        const index2 = Math.floor(Math.random() * 3);
        const index = Math.floor(Math.random() * 3);
        let repromptText = other[index2];
        let speakText = other[index];
        //let speakText = "What else can I help you with.";
        //let repromptText = "What else can I help you with";
        if (tryAgain === "true"){
            const timeoutId = setTimeout(() => {
              // Make the API call to mark the directive as complete
                 //working
                let progressiveApiResponsePromise = axios.post('https://api.amazonalexa.com/v1/directives', request, {
                  headers: {
                    Authorization: `Bearer ${apiAccessToken}`,
                    'Content-Type': 'application/json'
                  }
                })
                .then(response => {
                  console.log('Directive sent successfully!');
                })
                .catch(error => {
                  console.error('Error sending directive:', error);
                });
            
            
           
            },sayIt);
            //////////
            const apiUrl = apiCall+followUp+'&tryAgain='+tryAgain;
            let apiResponsePromise2 = axios.post(apiUrl, "\"trying again\"", {
              headers: {
                'Content-Type': 'application/json',
                accept: '*/*',
              },
            });
            

            //progressive call 
           
           // Get the API access token and request ID
            const apiAccessToken = handlerInput.requestEnvelope.context.System.apiAccessToken;
            const requestId = handlerInput.requestEnvelope.request.requestId;
        
           
            const index_filler = Math.floor(Math.random() * 8);
            const repromptText2 = fillers[index_filler];
            
           
           const directive = {
              type: 'VoicePlayer.Speak',
              speech: repromptText2, 
            };
            const request = {
              header: {
                requestId: requestId
              },
              directive: directive
            };
            /////////////////////////////////////
            
            var speakOutput2 = await apiResponsePromise2;
            let currentTime = Date.now();
            while (speakOutput2.data === "Still working on that" && currentTime-startTime < timeOut){
                tryAgain = "true";
                //counter++;
                const apiUrl = apiCall+followUp+'&tryAgain='+tryAgain;
                let apiResponsePromise2 = axios.post(apiUrl, "\"trying again\"", {
                  headers: {
                    //Authorization: authToken,
                    'Content-Type': 'application/json',
                    accept: '*/*',
                  },
            });
            speakOutput2 = await apiResponsePromise2;
            currentTime = Date.now();

            }
            clearTimeout(timeoutId);
            //var repromptText = "";
            if (speakOutput2.data === "Still working on that"){
                tryAgain = "true";
                repromptText = "Should I continue?";
                const index_meanwhile = Math.floor(Math.random() * 6);
                const attributesManager = handlerInput.attributesManager;
                let attributes = await attributesManager.getPersistentAttributes() || {};
                var counter = attributes.hasOwnProperty('counter')? attributes.counter : 0;
                speakText = meanwhile[index_meanwhile] + filler_questions[counter];
                if (counter >= index_max)
                {
                    counter = -1;
                }
                counter++;
                attributes = {"counter":counter};
                
                attributesManager.setPersistentAttributes(attributes);
                await attributesManager.savePersistentAttributes();
                questionAsked = true;
                
            }
            else{
                tryAgain = "false";
                const index3 = Math.floor(Math.random() * 3);
                repromptText = other[index3];
                if (questionAsked)
                {
                    const index4 = Math.floor(Math.random() * 5);
                    speakText = acknowledge[index4] + speakOutput2.data;
                    questionAsked = false;
                }
                else{
                    speakText = speakOutput2.data;
                }
                
            }
        
        }
        return handlerInput.responseBuilder
            .speak(speakText)
            .reprompt(repromptText)
            .getResponse();
    }
};

const NoIntentHandler = {
    canHandle(handlerInput) {
        return Alexa.getRequestType(handlerInput.requestEnvelope) === 'IntentRequest'
            && (Alexa.getIntentName(handlerInput.requestEnvelope) === 'AMAZON.NoIntent'
            || Alexa.getIntentName(handlerInput.requestEnvelope) === 'TryAgainIntent');
    },
    async handle(handlerInput) {

        let startTime = Date.now();
        const index2 = Math.floor(Math.random() * 3);
        const index = Math.floor(Math.random() * 3);
        let repromptText = other[index2];
        let speakText = other[index];
        if (tryAgain === "true"){
            const timeoutId = setTimeout(() => {

              // Make the API call to mark the directive as complete
                 //working
                let progressiveApiResponsePromise = axios.post('https://api.amazonalexa.com/v1/directives', request, {
                  headers: {
                    Authorization: `Bearer ${apiAccessToken}`,
                    'Content-Type': 'application/json'
                  }
                })
                .then(response => {
                  console.log('Directive sent successfully!');
                })
                .catch(error => {
                  console.error('Error sending directive:', error);
                });
            

           
            },sayIt);
            //////////
            const apiUrl = apiCall+followUp+'&tryAgain='+tryAgain;
            //let counter = 0;
            let apiResponsePromise2 = axios.post(apiUrl, "\"trying again\"", {
              headers: {
                'Content-Type': 'application/json',
                accept: '*/*',
              },
            });

            //progressive call 
           
           // Get the API access token and request ID
            const apiAccessToken = handlerInput.requestEnvelope.context.System.apiAccessToken;
            const requestId = handlerInput.requestEnvelope.request.requestId;
        
           
            const index_filler = Math.floor(Math.random() * 8);
            const repromptText2 = fillers[index_filler];
            
           
           const directive = {
              type: 'VoicePlayer.Speak',
              speech: repromptText2, 
            };
            const request = {
              header: {
                requestId: requestId
              },
              directive: directive
            };
            /////////////////////////////////////
            
            var speakOutput2 = await apiResponsePromise2;
            let currentTime = Date.now();
            while (speakOutput2.data === "Still working on that" && currentTime-startTime < timeOut){
                tryAgain = "true";
                //counter++;
                const apiUrl = apiCall+followUp+'&tryAgain='+tryAgain;
                let apiResponsePromise2 = axios.post(apiUrl, "\"trying again\"", {
                  headers: {
                    //Authorization: authToken,
                    'Content-Type': 'application/json',
                    accept: '*/*',
                  },
            });
            speakOutput2 = await apiResponsePromise2;
            currentTime = Date.now();

            }
            clearTimeout(timeoutId);
            if (speakOutput2.data === "Still working on that"){
                tryAgain = "true";
                repromptText = "Should I continue?";
                const index_meanwhile = Math.floor(Math.random() * 6);
                const attributesManager = handlerInput.attributesManager;
                let attributes = await attributesManager.getPersistentAttributes() || {};
                var counter = attributes.hasOwnProperty('counter')? attributes.counter : 0;
                speakText = meanwhile[index_meanwhile] + filler_questions[counter];
                if (counter >= index_max)
                {
                    counter = -1;
                }
                counter++;
                attributes = {"counter":counter};
                attributesManager.setPersistentAttributes(attributes);
                await attributesManager.savePersistentAttributes();
                questionAsked = true;
                
            }
            else{
                tryAgain = "false";
                const index3 = Math.floor(Math.random() * 3);
                repromptText = other[index3];
                if (questionAsked)
                {
                    const index4 = Math.floor(Math.random() * 5);
                    speakText = acknowledge[index4] + speakOutput2.data;
                    questionAsked = false;
                }
                else{
                    speakText = speakOutput2.data;
                }
            }
            return handlerInput.responseBuilder
            .speak(speakText)
            .reprompt(repromptText)
            .getResponse();
        
        }
        else{
            const index_bye = Math.floor(Math.random() * 5);
            const speakOutput = "If that's all" + bye[index_bye];
            return handlerInput.responseBuilder
                .speak(speakOutput)
                .reprompt("")
                .getResponse();
        }
    }
};

// Health Summary Handlers
const HealthSummaryLaunchHandler = {
    canHandle(handlerInput) {
        const requestType = Alexa.getRequestType(handlerInput.requestEnvelope);
        const intentName = Alexa.getIntentName(handlerInput.requestEnvelope);
        
        // Handle IntentRequest with HealthSummaryIntent (user said "open health summary")
        if (requestType === 'IntentRequest' && intentName === 'HealthSummaryIntent') {
            return true;
        }
        
        // Also handle LaunchRequest if already in health summary mode
        if (requestType === 'LaunchRequest') {
            const sessionAttributes = handlerInput.attributesManager.getSessionAttributes();
            return sessionAttributes.healthSummaryMode === true;
        }
        
        return false;
    },
    
    handle(handlerInput) {
        const sessionAttributes = handlerInput.attributesManager.getSessionAttributes();
        sessionAttributes.healthSummaryMode = true;
        sessionAttributes.sectionIndex = 0;
        sessionAttributes.correctionCount = 0;
        sessionAttributes.waitingForTeachBack = false;
        sessionAttributes.currentSection = null;
        sessionAttributes.currentSimplified = null;
        sessionAttributes.currentOriginal = null;
        sessionAttributes.sectionType = null;
        
        handlerInput.attributesManager.setSessionAttributes(sessionAttributes);
        
        const speakOutput = "Welcome back. I'll read your health summary one step at a time and make sure everything is clear as we go. Are you ready to start?";
        
        return handlerInput.responseBuilder
            .speak(speakOutput)
            .reprompt("Are you ready to start?")
            .getResponse();
    }
};

const ReadHealthSummarySectionHandler = {
    canHandle(handlerInput) {
        const sessionAttributes = handlerInput.attributesManager.getSessionAttributes();
        if (!sessionAttributes.healthSummaryMode || sessionAttributes.waitingForTeachBack) {
            return false;
        }
        
        const requestType = Alexa.getRequestType(handlerInput.requestEnvelope);
        const intentName = Alexa.getIntentName(handlerInput.requestEnvelope);
        
        // Handle "yes" to start (when no section has been read yet)
        if (requestType === 'IntentRequest' && intentName === 'AMAZON.YesIntent') {
            // Only handle if we haven't read a section yet (currentSection is null and sectionIndex is 0)
            return sessionAttributes.currentSection === null && (sessionAttributes.sectionIndex || 0) === 0;
        }
        
        return false;
    },
    
    async handle(handlerInput) {
        const sessionAttributes = handlerInput.attributesManager.getSessionAttributes();
        const sectionIndex = sessionAttributes.sectionIndex || 0;
        
        if (sectionIndex >= AVS_SAMPLES.length) {
            return handlerInput.responseBuilder
                .speak("We've gone through all sections of your health summary. Is there anything else you'd like me to repeat?")
                .reprompt("Is there anything else?")
                .getResponse();
        }
        
        const originalText = AVS_SAMPLES[sectionIndex];
        
        try {
            // Get simplified version from API
            const result = await callSimplifyAPI(originalText);
            const simplifiedText = result.simplified || result.simplifiedText || originalText;
            
            // Determine section type for teach-back evaluation
            let sectionType = 'general';
            let teachBackQuestion = '';
            
            if (sectionIndex === 0) {
                sectionType = 'medications';
                teachBackQuestion = "Before we move on, just to make sure I explained it clearly — how will you take these medicines each day?";
            } else if (sectionIndex === 1) {
                sectionType = 'followup';
                teachBackQuestion = "How does that sound? Can you tell me in your own words what you'll do next?";
            } else {
                teachBackQuestion = "Does that make sense? Can you tell me what you understood?";
            }
            
            // Update session attributes
            sessionAttributes.currentSection = sectionIndex;
            sessionAttributes.currentSimplified = simplifiedText;
            sessionAttributes.currentOriginal = originalText;
            sessionAttributes.sectionType = sectionType;
            sessionAttributes.waitingForTeachBack = true;
            sessionAttributes.correctionCount = 0;
            
            handlerInput.attributesManager.setSessionAttributes(sessionAttributes);
            
            let speakOutput = "";
            if (sectionIndex === 0) {
                speakOutput = `Here's the first part. ${simplifiedText} ${teachBackQuestion}`;
            } else if (sectionIndex === 1) {
                speakOutput = `Okay, here's the next part. ${simplifiedText} ${teachBackQuestion}`;
            } else {
                speakOutput = `Okay, here's the next part. ${simplifiedText} ${teachBackQuestion}`;
            }
            
            return handlerInput.responseBuilder
                .speak(speakOutput)
                .reprompt(teachBackQuestion)
                .getResponse();
                
        } catch (error) {
            console.error('Error calling SimplifyAVS API:', error);
            return handlerInput.responseBuilder
                .speak("Sorry, I had trouble reading your summary. Please try again.")
                .getResponse();
        }
    }
};

const TeachBackResponseHandler = {
    canHandle(handlerInput) {
        const sessionAttributes = handlerInput.attributesManager.getSessionAttributes();
        if (!sessionAttributes.healthSummaryMode || !sessionAttributes.waitingForTeachBack) {
            return false;
        }
        
        const requestType = Alexa.getRequestType(handlerInput.requestEnvelope);
        const intentName = Alexa.getIntentName(handlerInput.requestEnvelope);
        
        // Handle any user response when waiting for teach-back
        // Exclude "yes" and "no" as they might be for other purposes
        if (requestType === 'IntentRequest') {
            // If it's a specific teach-back intent or fallback (user speaking)
            if (intentName === 'TeachBackResponseIntent' || 
                intentName === 'AMAZON.FallbackIntent' ||
                (intentName !== 'AMAZON.YesIntent' && intentName !== 'AMAZON.NoIntent' && 
                 intentName !== 'AMAZON.StopIntent' && intentName !== 'AMAZON.CancelIntent')) {
                return true;
            }
        }
        
        return false;
    },
    
    async handle(handlerInput) {
        const sessionAttributes = handlerInput.attributesManager.getSessionAttributes();
        const correctionCount = sessionAttributes.correctionCount || 0;
        const sectionType = sessionAttributes.sectionType || 'general';
        const currentOriginal = sessionAttributes.currentOriginal || '';
        const currentSimplified = sessionAttributes.currentSimplified || '';
        
        // Get user's response
        let userResponse = '';
        const request = handlerInput.requestEnvelope.request;
        
        if (request && request.type === 'IntentRequest' && request.intent) {
            // For FallbackIntent, get the query slot
            if (request.intent.name === 'AMAZON.FallbackIntent') {
                const querySlot = request.intent.slots && request.intent.slots.query;
                userResponse = querySlot ? querySlot.value : '';
            } 
            // For TeachBackResponseIntent, get the response slot
            else if (request.intent.name === 'TeachBackResponseIntent') {
                const responseSlot = request.intent.slots && request.intent.slots.response;
                userResponse = responseSlot ? responseSlot.value : '';
            }
            // For other intents, try to get any slot value
            else if (request.intent.slots) {
                const slots = request.intent.slots;
                // Try common slot names
                if (slots.response) {
                    userResponse = slots.response.value || '';
                } else if (slots.query) {
                    userResponse = slots.query.value || '';
                } else if (slots.text) {
                    userResponse = slots.text.value || '';
                }
            }
        }
        
        // If still no response, check for "I don't know" patterns
        if (!userResponse) {
            // Check if user said something indicating they don't know
            const intentName = Alexa.getIntentName(handlerInput.requestEnvelope);
            if (intentName === 'AMAZON.FallbackIntent') {
                // Try to extract from the raw request if available
                userResponse = "I don't know";
            } else {
                userResponse = "I don't know";
            }
        }
        
        // Evaluate teach-back response
        const evaluation = evaluateTeachBack(userResponse, currentOriginal, sectionType, correctionCount);
        
        if (evaluation.understood || correctionCount >= 2) {
            // User understood or we've reached max corrections
            sessionAttributes.waitingForTeachBack = false;
            sessionAttributes.correctionCount = 0;
            
            let speakOutput = evaluation.feedback;
            // The feedback already includes "Want to hear the next part?" if needed
            
            handlerInput.attributesManager.setSessionAttributes(sessionAttributes);
            
            return handlerInput.responseBuilder
                .speak(speakOutput)
                .reprompt("Would you like to continue to the next section?")
                .getResponse();
        } else {
            // Need correction
            sessionAttributes.correctionCount = correctionCount + 1;
            handlerInput.attributesManager.setSessionAttributes(sessionAttributes);
            
            return handlerInput.responseBuilder
                .speak(evaluation.feedback)
                .reprompt("Can you tell me again?")
                .getResponse();
        }
    }
};

const ContinueHealthSummaryHandler = {
    canHandle(handlerInput) {
        const sessionAttributes = handlerInput.attributesManager.getSessionAttributes();
        if (!sessionAttributes.healthSummaryMode || sessionAttributes.waitingForTeachBack) {
            return false;
        }
        
        const requestType = Alexa.getRequestType(handlerInput.requestEnvelope);
        const intentName = Alexa.getIntentName(handlerInput.requestEnvelope);
        
        // Handle "yes" to continue after teach-back is complete (only if we've already read at least one section)
        if (requestType === 'IntentRequest' && intentName === 'AMAZON.YesIntent') {
            // Only handle if we've already read a section (sectionIndex > 0 or currentSection is set)
            return sessionAttributes.currentSection !== null || (sessionAttributes.sectionIndex || 0) > 0;
        }
        
        return false;
    },
    
    handle(handlerInput) {
        const sessionAttributes = handlerInput.attributesManager.getSessionAttributes();
        sessionAttributes.sectionIndex = (sessionAttributes.sectionIndex || 0) + 1;
        sessionAttributes.waitingForTeachBack = false;
        sessionAttributes.correctionCount = 0;
        sessionAttributes.currentSection = null;
        sessionAttributes.currentSimplified = null;
        sessionAttributes.currentOriginal = null;
        
        handlerInput.attributesManager.setSessionAttributes(sessionAttributes);
        
        // Trigger reading next section
        return ReadHealthSummarySectionHandler.handle(handlerInput);
    }
};

const HelpIntentHandler = {
    canHandle(handlerInput) {
        return Alexa.getRequestType(handlerInput.requestEnvelope) === 'IntentRequest'
            && Alexa.getIntentName(handlerInput.requestEnvelope) === 'AMAZON.HelpIntent';
    },
    handle(handlerInput) {
        const speakOutput = 'Is there something else you would like to know? Try saying chatbot before your question if you are trying to ask the voice assistant something';

        return handlerInput.responseBuilder
            .speak(speakOutput)
            .reprompt(speakOutput)
            .getResponse();
    }
};

const CancelAndStopIntentHandler = {
    canHandle(handlerInput) {
        return Alexa.getRequestType(handlerInput.requestEnvelope) === 'IntentRequest'
            && (Alexa.getIntentName(handlerInput.requestEnvelope) === 'AMAZON.CancelIntent'
                || Alexa.getIntentName(handlerInput.requestEnvelope) === 'AMAZON.StopIntent');
    },
    handle(handlerInput) {
        const sessionAttributes = handlerInput.attributesManager.getSessionAttributes();
        const speakOutput = sessionAttributes.healthSummaryMode ? 'Goodbye!' : 'Goodbye!';

        // Clear health summary mode if active
        if (sessionAttributes.healthSummaryMode) {
            sessionAttributes.healthSummaryMode = false;
            handlerInput.attributesManager.setSessionAttributes(sessionAttributes);
        }

        return handlerInput.responseBuilder
            .speak(speakOutput)
            .getResponse();
    }
};
/* *
 * FallbackIntent triggers when a customer says something that doesn’t map to any intents in your skill
 * It must also be defined in the language model (if the locale supports it)
 * This handler can be safely added but will be ingnored in locales that do not support it yet 
 * */
const FallbackIntentHandler = {
    canHandle(handlerInput) {
        return Alexa.getRequestType(handlerInput.requestEnvelope) === 'IntentRequest'
            && Alexa.getIntentName(handlerInput.requestEnvelope) === 'AMAZON.FallbackIntent';
    },
    async handle(handlerInput) {
        let startTime = Date.now();
        var speakText = 'Sorry, I don\'t know about that. Is there something else you would like to know? Try saying echo or chatbot before your question if you are trying to ask the voice assistant something.';
        
        const index3 = Math.floor(Math.random() * 3);
        var repromptText = other[index3];
        if (tryAgain === "true"){
            
            const timeoutId = setTimeout(() => {

              // Make the API call to mark the directive as complete
                 //working
                let progressiveApiResponsePromise = axios.post('https://api.amazonalexa.com/v1/directives', request, {
                  headers: {
                    Authorization: `Bearer ${apiAccessToken}`,
                    'Content-Type': 'application/json'
                  }
                })
                .then(response => {
                  console.log('Directive sent successfully!');
                })
                .catch(error => {
                  console.error('Error sending directive:', error);
                });
            

            
           
            },sayIt);
            //////////
            
            const apiUrl = apiCall+followUp+'&tryAgain='+tryAgain;
            let apiResponsePromise3 = axios.post(apiUrl, "\"trying again\"", {
              headers: {
                'Content-Type': 'application/json',
                accept: '*/*',
              },
            });
            
            
            //////// working code
            //progressive call 
           
           // Get the API access token and request ID
            const apiAccessToken = handlerInput.requestEnvelope.context.System.apiAccessToken;
            const requestId = handlerInput.requestEnvelope.request.requestId;
        
           
            const index_filler = Math.floor(Math.random() * 8);
            const repromptText2 = fillers[index_filler];
            
           
           const directive = {
              type: 'VoicePlayer.Speak',
              speech: repromptText2, 
            };
            const request = {
              header: {
                requestId: requestId
              },
              directive: directive
            };
            /////////////////////////////////////
            
            var speakOutput3 = await apiResponsePromise3;
            let currentTime = Date.now();
            while (speakOutput3.data === "Still working on that" && currentTime-startTime < timeOut){
                tryAgain = "true";
                //counter++;
                const apiUrl = apiCall+followUp+'&tryAgain='+tryAgain;
                let apiResponsePromise3 = axios.post(apiUrl, "\"trying again\"", {
                  headers: {
                    //Authorization: authToken,
                    'Content-Type': 'application/json',
                    accept: '*/*',
                  },
            });
            speakOutput3 = await apiResponsePromise3;
            currentTime = Date.now();

            }
            clearTimeout(timeoutId);
            if (speakOutput3.data === "Still working on that"){
                tryAgain = "true";
                repromptText = "Should I continue?";
                const index_meanwhile = Math.floor(Math.random() * 6);
                const attributesManager = handlerInput.attributesManager;
                let attributes = await attributesManager.getPersistentAttributes() || {};
                var counter = attributes.hasOwnProperty('counter')? attributes.counter : 0;
                speakText = meanwhile[index_meanwhile] + filler_questions[counter];
                if (counter >= index_max)
                {
                    counter = -1;
                }
                counter++;
                attributes = {"counter":counter};
                attributesManager.setPersistentAttributes(attributes);
                await attributesManager.savePersistentAttributes();
                questionAsked = true;
            }
            else{
                tryAgain = "false";
                const index4 = Math.floor(Math.random() * 3);
                repromptText = other[index4];
                if (questionAsked)
                {
                    const index4 = Math.floor(Math.random() * 5);
                    speakText = acknowledge [index4]  + speakOutput3.data;
                    questionAsked = false;
                }
                else{
                    speakText = speakOutput3.data;
                }
            }
        }
        
        return handlerInput.responseBuilder
            .speak(speakText) //"fallback" + 
            .reprompt(repromptText)
            .getResponse();
    }
};
/* *
 * SessionEndedRequest notifies that a session was ended. This handler will be triggered when a currently open 
 * session is closed for one of the following reasons: 1) The user says "exit" or "quit". 2) The user does not 
 * respond or says something that does not match an intent defined in your voice model. 3) An error occurs 
 * */
const SessionEndedRequestHandler = {
    canHandle(handlerInput) {
        return Alexa.getRequestType(handlerInput.requestEnvelope) === 'SessionEndedRequest';
    },
    handle(handlerInput) {
        console.log(`~~~~ Session ended: ${JSON.stringify(handlerInput.requestEnvelope)}`);
        // Any cleanup logic goes here.
        tryAgain = "false";
        followUp = "false";
        return handlerInput.responseBuilder.getResponse(); // notice we send an empty response
    }
};
/* *
 * The intent reflector is used for interaction model testing and debugging.
 * It will simply repeat the intent the user said. You can create custom handlers for your intents 
 * by defining them above, then also adding them to the request handler chain below 
 * */
const IntentReflectorHandler = {
    canHandle(handlerInput) {
        return Alexa.getRequestType(handlerInput.requestEnvelope) === 'IntentRequest';
    },
    handle(handlerInput) {
        const intentName = Alexa.getIntentName(handlerInput.requestEnvelope);
        const speakOutput = `You just triggered ${intentName}`;

        return handlerInput.responseBuilder
            .speak(speakOutput)
            //.reprompt('add a reprompt if you want to keep the session open for the user to respond')
            .getResponse();
    }
};
/**
 * Generic error handling to capture any syntax or routing errors. If you receive an error
 * stating the request handler chain is not found, you have not implemented a handler for
 * the intent being invoked or included it in the skill builder below 
 * */
const ErrorHandler = {
    canHandle() {
        return true;
    },
    handle(handlerInput, error) {
        const speakOutput = 'Sorry, I had trouble doing what you asked. Please try again.';
        console.log(`~~~~ Error handled: ${JSON.stringify(error)}`);
        //tryAgain = "false";
        return handlerInput.responseBuilder
            .speak(speakOutput)
            .reprompt(speakOutput)
            .getResponse();
    }
};

/**
 * This handler acts as the entry point for your skill, routing all request and response
 * payloads to the handlers above. Make sure any new handlers or interceptors you've
 * defined are included below. The order matters - they're processed top to bottom 
 * */
exports.handler = Alexa.SkillBuilders.custom()
    .addRequestHandlers(
        HealthSummaryLaunchHandler,
        ReadHealthSummarySectionHandler,
        TeachBackResponseHandler,
        ContinueHealthSummaryHandler,
        LaunchRequestHandler,
        AskChatGPTIntentHandler,
        TryAgainIntentHandler,
        NoIntentHandler,
        HelpIntentHandler,
        CancelAndStopIntentHandler,
        FallbackIntentHandler,
        SessionEndedRequestHandler,
        IntentReflectorHandler)
        //NavigateHomeIntentHandler)
    .addErrorHandlers(
        ErrorHandler)
    .withCustomUserAgent('sample/hello-world/v1.2')
    .withPersistenceAdapter(
        new ddbAdapter.DynamoDbPersistenceAdapter({
            tableName: process.env.DYNAMODB_PERSISTENCE_TABLE_NAME,
            createTable: false,
            dynamoDBClient: new AWS.DynamoDB({apiVersion: 'latest', region: process.env.DYNAMODB_PERSISTENCE_REGION})
        })
    )
    .lambda();