import React, { useState } from 'react';
import { 
  X, 
  ArrowLeft,
  Sparkles, 
  Send, 
  AlertTriangle, 
  CheckCircle2, 
  Stethoscope, 
  PhoneCall, 
  ArrowRight, 
  RotateCw,
  User,
  HeartPulse,
  Info
} from 'lucide-react';
import { triageSymptomsOffline } from '../../services/aiTriage';
import { Doctor, Slot } from '../../types';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';

interface AiTriageAssistantModalProps {
  isOpen?: boolean;
  onClose: () => void;
  onSelectDoctor: (doctor: Doctor) => void;
  onDirectBookSlot?: (doctor: Doctor, slot: Slot) => void;
}

interface ChatMessage {
  id: string;
  sender: 'ai' | 'user';
  text: string;
  timestamp: number;
  recommendation?: {
    specialty: string;
    categoryId: string;
    reason: string;
    redFlagWarning?: string;
  };
}

export const AiTriageAssistantModal: React.FC<AiTriageAssistantModalProps> = ({
  isOpen = true,
  onClose,
  onSelectDoctor,
}) => {
  const [messages, setMessages] = useState<ChatMessage[]>([
    {
      id: 'init-1',
      sender: 'ai',
      text: 'Namaste! I am the MedLink Clinical Symptom Assistant. Tell me what symptoms or health concerns you are experiencing today.',
      timestamp: Date.now(),
    },
  ]);
  const [inputText, setInputText] = useState<string>('');
  const [isAnalyzing, setIsAnalyzing] = useState<boolean>(false);
  const [suggestedDoctors, setSuggestedDoctors] = useState<Doctor[]>([]);

  if (isOpen === false) return null;

  const handleSendMessage = async (e: React.FormEvent) => {
    e.preventDefault();
    const query = inputText.trim();
    if (!query) return;

    nativeFeedback.tap();
    const userMsg: ChatMessage = {
      id: `usr-${Date.now()}`,
      sender: 'user',
      text: query,
      timestamp: Date.now(),
    };

    setMessages((prev) => [...prev, userMsg]);
    setInputText('');
    setIsAnalyzing(true);

    // Simulate AI clinical triage analysis
    setTimeout(async () => {
      const triage = triageSymptomsOffline(query);
      
      // Emergency red-flag detection
      let redFlagWarning: string | undefined;
      const lower = query.toLowerCase();
      if (lower.includes('chest pain') || lower.includes('cant breathe') || lower.includes('breathless') || lower.includes('loss of consciousness') || lower.includes('paralysis')) {
        redFlagWarning = 'CRITICAL RED FLAG: Severe chest pain or acute breathing difficulty may be life-threatening. If this is an active emergency, please call 108 or 112 immediately or proceed to the nearest emergency trauma center.';
        nativeFeedback.warning();
      }

      // Fetch matching verified doctors
      const allDoctors = await dbService.getDoctors();
      const matched = allDoctors.filter(
        (d) => d.categoryId === triage.suggestedCategoryId || d.specialization.toLowerCase().includes(triage.categoryName.toLowerCase())
      );
      setSuggestedDoctors(matched);

      const aiMsg: ChatMessage = {
        id: `ai-${Date.now()}`,
        sender: 'ai',
        text: `Based on your description, I recommend scheduling a consultation with a **${triage.categoryName}**.\n\n${triage.reasoning}`,
        timestamp: Date.now(),
        recommendation: {
          specialty: triage.categoryName,
          categoryId: triage.suggestedCategoryId,
          reason: triage.reasoning,
          redFlagWarning,
        },
      };

      setMessages((prev) => [...prev, aiMsg]);
      setIsAnalyzing(false);
      nativeFeedback.success();
    }, 700);
  };

  const handleQuickSymptom = (text: string) => {
    setInputText(text);
  };

  return (
    <div className="w-full max-w-2xl mx-auto space-y-4 pb-12 animate-in fade-in-50 duration-200">
      {/* Top Header */}
      <div className="flex items-center justify-between bg-white border border-[#c3c6d6]/60 rounded-2xl px-4 py-3 shadow-xs">
        <button
          onClick={() => {
            onClose();
            nativeFeedback.tap();
          }}
          className="flex items-center space-x-2 text-slate-700 hover:text-[#003d9b] font-bold text-xs transition-colors cursor-pointer"
        >
          <ArrowLeft className="w-4 h-4 text-[#003d9b]" />
          <span>Back</span>
        </button>

        <h2 className="text-sm font-extrabold text-[#0b1c30] flex items-center space-x-1.5">
          <Sparkles className="w-4 h-4 text-[#003d9b]" />
          <span>AI Symptom Triage</span>
        </h2>

        <span className="text-[10px] font-bold uppercase tracking-wider text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full border border-emerald-200">
          DPDP Safe
        </span>
      </div>

      <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl h-[650px] max-h-[80vh] flex flex-col text-[#0b1c30] shadow-xs overflow-hidden">
        {/* Messages Body */}
        <div className="flex-1 p-4 overflow-y-auto space-y-4 text-xs">
          {messages.map((msg) => (
            <div
              key={msg.id}
              className={`flex ${msg.sender === 'user' ? 'justify-end' : 'justify-start'}`}
            >
              <div
                className={`max-w-[85%] sm:max-w-[75%] rounded-2xl p-3.5 space-y-2 ${
                  msg.sender === 'user'
                    ? 'bg-[#003d9b] text-white rounded-br-none shadow-md shadow-[#003d9b]/20'
                    : 'bg-slate-50 border border-slate-200 text-slate-800 rounded-bl-none shadow-xs'
                }`}
              >
                <p className="whitespace-pre-line leading-relaxed">{msg.text}</p>

                {/* Red Flag Critical Warning */}
                {msg.recommendation?.redFlagWarning && (
                  <div className="bg-rose-50 border border-rose-200 text-rose-800 p-2.5 rounded-xl text-xs space-y-1.5">
                    <div className="flex items-center space-x-1.5 font-bold text-rose-700">
                      <AlertTriangle className="w-4 h-4 shrink-0" />
                      <span>Immediate Medical Attention Notice</span>
                    </div>
                    <p className="text-[11px] leading-tight">{msg.recommendation.redFlagWarning}</p>
                    <a
                      href="tel:108"
                      className="inline-flex items-center space-x-1.5 bg-rose-600 hover:bg-rose-700 text-white font-bold px-3 py-1 rounded-lg text-xs"
                    >
                      <PhoneCall className="w-3.5 h-3.5" />
                      <span>Call 108 Emergency Ambulance</span>
                    </a>
                  </div>
                )}

                {/* Matching Doctors Shortcut */}
                {msg.recommendation && suggestedDoctors.length > 0 && (
                  <div className="pt-2 border-t border-slate-200 space-y-1.5">
                    <span className="text-[10px] font-extrabold uppercase text-[#003d9b] tracking-wider block">
                      Recommended Verified Specialists:
                    </span>
                    {suggestedDoctors.map((doc) => (
                      <div
                        key={doc.id}
                        onClick={() => {
                          onSelectDoctor(doc);
                        }}
                        className="bg-white hover:bg-[#eff4ff] border border-slate-200 p-2.5 rounded-xl flex items-center justify-between cursor-pointer transition-colors shadow-xs"
                      >
                        <div className="flex items-center space-x-2">
                          <img
                            src={doc.avatarUrl}
                            alt={doc.name}
                            className="w-8 h-8 rounded-full object-cover border border-slate-200"
                          />
                          <div>
                            <span className="font-bold text-slate-900 block text-xs">{doc.name}</span>
                            <span className="text-[10px] text-slate-500">{doc.qualification} &bull; ₹{doc.consultationFee}</span>
                          </div>
                        </div>
                        <ArrowRight className="w-4 h-4 text-[#003d9b]" />
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </div>
          ))}

          {isAnalyzing && (
            <div className="flex items-center space-x-2 text-slate-500 text-xs pl-2">
              <RotateCw className="w-3.5 h-3.5 animate-spin text-[#003d9b]" />
              <span>Analyzing clinical symptoms &amp; guidelines...</span>
            </div>
          )}
        </div>

        {/* Quick Symptom Chips */}
        <div className="px-4 py-2 bg-slate-50 border-t border-slate-200 flex items-center space-x-2 overflow-x-auto no-scrollbar text-xs">
          <span className="text-[10px] font-bold text-slate-400 uppercase shrink-0">Common:</span>
          {['High fever & body ache', 'Chest tightness & palpitations', 'Child has ear pain & cold', 'Skin rash & itching', 'Severe lower back pain'].map((symptom) => (
            <button
              key={symptom}
              type="button"
              onClick={() => handleQuickSymptom(symptom)}
              className="bg-white hover:bg-[#eff4ff] text-slate-700 hover:text-[#003d9b] border border-slate-200 px-2.5 py-1 rounded-full whitespace-nowrap text-[11px] font-medium transition-colors shrink-0 shadow-xs cursor-pointer"
            >
              {symptom}
            </button>
          ))}
        </div>

        {/* Input Bar */}
        <form onSubmit={handleSendMessage} className="p-3 bg-white border-t border-slate-200 flex items-center space-x-2">
          <input
            type="text"
            value={inputText}
            onChange={(e) => setInputText(e.target.value)}
            placeholder="Type your symptoms (e.g., headache for 2 days)..."
            className="flex-1 bg-slate-50 border border-slate-200 focus:border-[#003d9b] focus:bg-white rounded-2xl px-4 py-2.5 text-xs text-slate-800 placeholder:text-slate-400 focus:outline-none transition-all shadow-xs"
          />
          <button
            type="submit"
            disabled={!inputText.trim() || isAnalyzing}
            className="bg-[#003d9b] hover:bg-[#002d73] disabled:opacity-40 text-white p-2.5 rounded-2xl transition-all shadow-md shadow-[#003d9b]/20 cursor-pointer"
          >
            <Send className="w-4 h-4" />
          </button>
        </form>
      </div>
    </div>
  );
};
