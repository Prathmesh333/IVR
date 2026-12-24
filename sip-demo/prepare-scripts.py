"""Prepare exact Hindi scripts; this file does not synthesize any audio."""
import json
from pathlib import Path

root = Path(__file__).resolve().parent
data = json.loads((root / 'menus.json').read_text(encoding='utf-8'))
scripts = {}
for menu in data['menus']:
    for index, item in enumerate(menu['items'], 1):
        if item[2] in ('block', 'verify'):
            continue
        text = item[3]
        if 'स्क्रीन' in text:
            text = 'आपका डेमो अनुरोध दर्ज हो गया है। यह केवल प्रदर्शन है। कोई वास्तविक शिकायत, कॉल या संदेश नहीं भेजा गया है।'
        if menu['id'] == 'balance' and index == 1:
            text = 'आपके नमूना खाते का उपलब्ध बैलेंस चौबीस हज़ार आठ सौ पचास रुपये है। यह वास्तविक बैंक डेटा नहीं है।'
        if menu['id'] == 'balance' and index == 2:
            text = 'नमूना लेनदेन: किराने के आठ सौ पचास रुपये, बिजली के बारह सौ रुपये, और दस हज़ार रुपये जमा।'
        if menu['id'] == 'cards' and index == 3:
            text = 'नमूना दैनिक सीमा: एटीएम से बीस हज़ार रुपये, और खरीदारी के लिए पचास हज़ार रुपये।'
        if menu['id'] == 'payments' and index == 2:
            text = 'आपका नमूना ट्रांसफर अभी प्रक्रिया में है। यह केवल प्रदर्शन है। कोई वास्तविक पैसा नहीं भेजा गया है।'
        if menu['id'] == 'complaints' and index == 2:
            text = 'आपकी नमूना शिकायत की समीक्षा जारी है। यह केवल पहले से तय की गई डेमो स्थिति है।'
        scripts[f"{menu['id']}-{index}"] = text

scripts.update({
    'navigation': 'पिछले मेनू के लिए स्टार, मुख्य मेनू के लिए शून्य, और दोबारा सुनने के लिए हैश दबाएँ।',
    'confirm-card': 'क्या आप अपना नमूना डेबिट कार्ड ब्लॉक करना चाहते हैं? पुष्टि के लिए एक, रद्द करने के लिए दो, और दोबारा सुनने के लिए हैश दबाएँ।',
    'confirm-payment': 'डेमो स्टोर को पच्चीस सौ रुपये का भुगतान रुका है। क्या यह भुगतान आपने शुरू किया था? हाँ के लिए एक, नहीं के लिए दो दबाएँ।',
    'card-blocked': 'आपका नमूना कार्ड ब्लॉक हो गया है। यह केवल प्रदर्शन है। कोई वास्तविक कार्ड प्रभावित नहीं हुआ है।',
    'cancelled': 'आपकी चुनी हुई कार्रवाई रद्द कर दी गई है। यह केवल एक डेमो है।',
    'payment-verified': 'आपने भुगतान की पुष्टि की है। अब भुगतान दोबारा करने के लिए एक दबाएँ। दोबारा प्रयास रद्द करने के लिए दो दबाएँ।',
    'payment-blocked': 'आपने यह भुगतान अस्वीकार किया है। नमूना भुगतान ब्लॉक है और इसे दोबारा नहीं किया जा सकता।',
    'payment-approved': 'आपका पच्चीस सौ रुपये का नमूना भुगतान सफल हो गया है। कोई वास्तविक पैसा नहीं भेजा गया है।',
    'invalid': 'यह विकल्प उपलब्ध नहीं है। कृपया सही विकल्प चुनें। वर्तमान संदेश दोबारा सुनने के लिए हैश दबाएँ।',
    'timeout': 'हमें आपका उत्तर नहीं मिला। कृपया कोई विकल्प चुनें। वर्तमान संदेश दोबारा सुनने के लिए हैश दबाएँ।',
    'goodbye': 'सारथी डेमो बैंक को कॉल करने के लिए धन्यवाद। आपका दिन शुभ हो।'
})
(root / 'scripts.hi.json').write_text(json.dumps(scripts, ensure_ascii=False, indent=2), encoding='utf-8')
entries = list(scripts.items())
batches = []
for offset in range(0, len(entries), 9):
    clips = [dict(id=key, text=text, start=i*16, end=(i+1)*16) for i, (key, text) in enumerate(entries[offset:offset+9])]
    batches.append(dict(name=f'sip-prompts-{offset//9+1}', seconds=len(clips)*16, clips=clips))
(root / 'audio-plan.json').write_text(json.dumps(batches, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'Prepared {len(scripts)} Hindi scripts in {len(batches)} recording batches.')
