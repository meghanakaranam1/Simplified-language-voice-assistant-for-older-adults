# Simplified VA - Alexa Health Summary Skill

An Alexa skill that helps users understand their health summaries through a teach-back methodology. The skill reads after-visit summaries (AVS) in simplified language and ensures comprehension through interactive teach-back sessions.

## Overview

This project consists of:
- **Alexa Skill** (`alexa-skill-code/`): Lambda function and interaction model for the Alexa skill
- **ChatGPT Web API** (`ChatGptWebAPI/`): .NET API that simplifies medical text using OpenAI
- **ChatGPT Middleman API** (`ChatGPTMiddlemanAPI/`): Middleware API for handling ChatGPT interactions

## Features

### Health Summary Teach-Back
- **Step-by-step reading**: Reads health summaries one section at a time
- **Simplified language**: Automatically converts medical jargon to plain language using AI
- **Interactive comprehension checks**: Uses teach-back methodology to ensure understanding
- **Correction handling**: Provides up to 2 corrections if the user doesn't understand initially
- **Session management**: Tracks progress through multiple sections

### Chatbot Functionality
- Conversational AI assistant for general queries
- Supports various question types (What, Who, Where, When, Why, How, etc.)
- Follow-up conversation handling
- Small talk integration during processing

## Project Structure

```
Simplified_VA/
├── alexa-skill-code/
│   ├── lambda/
│   │   ├── index.js              # Main Lambda handler
│   │   ├── package.json          # Node.js dependencies
│   │   └── util.js               # Utility functions
│   ├── interactionModels/
│   │   └── custom/
│   │       └── en-US.json        # Alexa interaction model
│   └── skill.json                # Skill manifest
├── ChatGptWebAPI/
│   └── ChatGPTWebAPI/
│       ├── Controllers/
│       │   └── ChatGptController.cs
│       └── Program.cs
├── ChatGPTMiddlemanAPI/
│   └── ChatGPTMiddlemanAPI/
│       └── Controllers/
│           └── WaitAPIController.cs
└── README.md
```

## Prerequisites

- Node.js 14.x or higher
- AWS Account with Lambda access
- Alexa Developer Account
- .NET 6.0 or higher (for API projects)
- OpenAI API key
- Google Cloud credentials (for Sheets integration)

## Setup Instructions

### 1. Alexa Skill Setup

1. **Install Dependencies**
   ```bash
   cd alexa-skill-code/lambda
   npm install
   ```

2. **Deploy Lambda Function**
   - Zip the lambda folder contents
   - Upload to AWS Lambda
   - Set handler to `index.handler`
   - Configure execution role with DynamoDB permissions

3. **Configure Alexa Skill**
   - Create new skill in Alexa Developer Console
   - Upload `interactionModels/custom/en-US.json` as the interaction model
   - Set invocation name (default: "voice assistant")
   - Link Lambda function ARN to the skill

### 2. API Setup

1. **ChatGPT Web API**
   ```bash
   cd ChatGptWebAPI/ChatGPTWebAPI
   dotnet restore
   dotnet build
   ```

2. **Configure API Settings**
   - Add OpenAI API key in `appsettings.json`
   - Configure Google Sheets credentials (`client_secrets.json`)
   - Set up Azure deployment (or local hosting)

3. **Deploy API**
   - Deploy to Azure App Service or preferred hosting
   - Update API URL in `alexa-skill-code/lambda/index.js`:
     ```javascript
     const API_URL = 'your-api-url.azurewebsites.net';
     ```

## Usage

### Starting Health Summary Session

**User**: "Alexa, open health summary"

**Alexa**: "Welcome back. I'll read your health summary one step at a time and make sure everything is clear as we go. Are you ready to start?"

**User**: "Yes"

**Alexa**: "Here's the first part. [Simplified text] Before we move on, just to make sure I explained it clearly — how will you take these medicines each day?"

### Teach-Back Flow

The skill implements a teach-back methodology:

1. **First Attempt**: User explains their understanding
2. **Correction 1** (if needed): Provides gentle correction
3. **Correction 2** (if needed): Provides more detailed explanation
4. **Move Forward**: After understanding or 2 corrections, proceeds to next section

### Example Scenarios

#### Scenario 1: Perfect Understanding
- User explains correctly → "Great job! You've got the timing right for both medications. Want to hear the next part?"

#### Scenario 2: One Correction Needed
- User misses one detail → "Good! You remembered metformin twice a day. Don't forget about lisinopril in the morning too. Can you tell me one more time how you'll take these medicines?"

#### Scenario 3: Two Corrections Needed
- User needs more help → "That's completely okay! Let me help you remember. You take lisinopril once in the morning, and metformin with breakfast and dinner. Want to hear the next part?"

## API Endpoints

### SimplifyAVS
- **Endpoint**: `POST /api/ChatGpt/SimplifyAVS`
- **Request Body**: `string` (AVS text)
- **Response**: 
  ```json
  {
    "original": "original text",
    "simplified": "simplified text"
  }
  ```

### GetOpenAIResponse
- **Endpoint**: `POST /api/ChatGpt/GetOpenAIResponse`
- **Request Body**: `string` (user query)
- **Response**: `string` (AI response)

## Configuration

### Environment Variables

**API Configuration:**
- OpenAI API key in `appsettings.json`
- Google Sheets credentials in `client_secrets.json`

### Customization

**AVS Samples**: Edit `AVS_SAMPLES` array in `index.js` to add/modify health summary sections:
```javascript
const AVS_SAMPLES = [
    "Your first section text here...",
    "Your second section text here...",
    // Add more sections
];
```

**API URL**: Update the API endpoint in `index.js`:
```javascript
const API_URL = 'your-api-url.azurewebsites.net';
```

## Acknowledgments

this work is inspired by : https://github.com/amamamahmood/ChatGPT-Alexa-WebAPI

