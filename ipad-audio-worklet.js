class Capture extends AudioWorkletProcessor {
  constructor(){super();this.buffer=new Float32Array(2048);this.pos=0}
  process(inputs){
    const channel=inputs[0]?.[0];
    if(channel) for(const sample of channel){
      this.buffer[this.pos++]=sample;
      if(this.pos===this.buffer.length){
        this.port.postMessage(this.buffer,[this.buffer.buffer]);
        this.buffer=new Float32Array(2048);this.pos=0;
      }
    }
    return true;
  }
}
registerProcessor('capture',Capture);
