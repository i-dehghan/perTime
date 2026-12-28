import { Injectable } from '@angular/core';

type BookingRole = 'customer'|'provider';
export type RealtimeEvent = 'booking.changed'|'membership.changed'|'sync';
type Listener = (event:RealtimeEvent) => void;
interface RoleSocket {
  listeners: Set<Listener>;
  socket: WebSocket|null;
  retry: ReturnType<typeof setTimeout>|null;
  delay: number;
}

/** Booking and membership read-model invalidation. The same-origin host supplies the role's
 * HttpOnly cookie; no credentials or business/customer IDs are passed in a URL
 * or websocket message. Every consumer reloads its normal authorized API. */
@Injectable({providedIn:'root'})
export class BookingRealtime {
  private readonly channels = new Map<BookingRole,RoleSocket>();

  subscribe(role:BookingRole, listener:Listener):()=>void {
    // The local HTTP-only engineering workspace and insecure contexts are not
    // permitted to open an authenticated socket.
    if(typeof window==='undefined'||window.location.protocol!=='https:'||typeof WebSocket==='undefined')
      return ()=>{};
    let channel=this.channels.get(role);
    if(!channel){
      channel={listeners:new Set(),socket:null,retry:null,delay:500};
      this.channels.set(role,channel);
    }
    channel.listeners.add(listener);
    if(channel.socket?.readyState===WebSocket.OPEN){
      queueMicrotask(()=>{if(channel.listeners.has(listener))listener('sync');});
    }else if(!channel.socket&&channel.retry===null)this.connect(role,channel);
    return ()=>{
      channel.listeners.delete(listener);
      if(channel.listeners.size===0){
        if(channel.retry!==null)clearTimeout(channel.retry);
        channel.retry=null;
        const socket=channel.socket;channel.socket=null;
        this.channels.delete(role);
        if(socket){socket.onclose=null;socket.onopen=null;socket.onmessage=null;socket.onerror=null;socket.close();}
      }
    };
  }

  private notify(channel:RoleSocket,event:RealtimeEvent){
    for(const listener of [...channel.listeners]){
      // One component callback must not disrupt delivery to other subscribers.
      try{listener(event);}catch{}
    }
  }

  private connect(role:BookingRole,channel:RoleSocket){
    if(this.channels.get(role)!==channel||!channel.listeners.size)return;
    const url=new URL('/api/v1/realtime/'+role,window.location.origin);
    url.protocol='wss:';
    const retry=()=>{
      if(this.channels.get(role)!==channel||!channel.listeners.size||channel.retry!==null)return;
      const delay=channel.delay+Math.floor(Math.random()*250);
      channel.delay=Math.min(channel.delay*2,30000);
      channel.retry=setTimeout(()=>{channel.retry=null;this.connect(role,channel);},delay);
    };
    let socket:WebSocket;
    try{socket=new WebSocket(url);}catch{retry();return;}
    channel.socket=socket;
    socket.onopen=()=>{
      if(channel.socket!==socket)return;
      channel.delay=500;
      // Reconnect may have missed any number of changes.
      this.notify(channel,'sync');
    };
    socket.onmessage=event=>{
      if(channel.socket!==socket)return;
      if(event.data==='booking.changed'||event.data==='membership.changed'||event.data==='sync')this.notify(channel,event.data);
    };
    socket.onerror=()=>{if(channel.socket===socket)socket.close();};
    socket.onclose=()=>{
      if(channel.socket!==socket)return;
      channel.socket=null;retry();
    };
  }
}
